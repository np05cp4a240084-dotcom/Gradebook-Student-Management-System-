using System.Globalization;
using Gradebook.Core.Data;
using Gradebook.Core.Models;
using Gradebook.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Services;

public record SubjectInput(int Id, string? Code, string? Name, string? Description, int Credits, int? SemesterId);
public record ComponentInput(int Id, int SubjectId, string? Name, ComponentType Type, decimal MaxMarks,
    decimal Weighting);

public record SubjectRow(int Id, string Code, string Name, int Credits, string ProgrammeCode, int SemesterNumber,
    int Components, decimal TotalWeighting);
public record ComponentRow(int Id, int SubjectId, string SubjectCode, string SubjectName, string Name,
    ComponentType Type, decimal MaxMarks, decimal Weighting);

/// <summary>Subjects and their assessment components.</summary>
public class SubjectService(IDbContextFactory<GradebookContext> factory, AppSession session)
{
    public static string TypeName(ComponentType type) => type switch
    {
        ComponentType.PracticalExam => "Practical exam",
        ComponentType.GroupCoursework => "Group coursework",
        ComponentType.UnseenExam => "Unseen exam",
        _ => type.ToString()
    };

    /// <summary>40.00 is written as 40, 33.50 as 33.5.</summary>
    public static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public async Task<Paged<SubjectRow>> ListAsync(string? search, int? programmeId, int? semesterNumber,
        int page, int pageSize)
    {
        var rows = (await AllAsync(programmeId, semesterNumber))
            .Where(r => search.Matches(r.Code, r.Name)).ToList();
        return Paged<SubjectRow>.From(rows, page, pageSize);
    }

    public async Task<List<SubjectRow>> AllAsync(int? programmeId = null, int? semesterNumber = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var subjects = await db.Subjects.AsNoTracking()
            .Where(s => programmeId == null || s.Semester!.ProgrammeId == programmeId)
            .Where(s => semesterNumber == null || s.Semester!.Number == semesterNumber)
            .Include(s => s.Semester!).ThenInclude(s => s.Programme)
            .Include(s => s.Components)
            .OrderBy(s => s.Code)
            .ToListAsync();

        // Added up in C# because SQLite cannot add decimal values exactly.
        return subjects.Select(s => new SubjectRow(s.Id, s.Code, s.Name, s.Credits, s.Semester!.Programme!.Code,
            s.Semester.Number, s.Components.Count, s.Components.Sum(c => c.Weighting))).ToList();
    }

    public async Task<Subject?> GetAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var subject = await db.Subjects.AsNoTracking()
            .Include(s => s.Semester!).ThenInclude(s => s.Programme)
            .Include(s => s.Components)
            .SingleOrDefaultAsync(s => s.Id == id);
        if (subject is not null) subject.Components = subject.Components.OrderBy(c => c.Id).ToList();
        return subject;
    }

    public async Task<Paged<ComponentRow>> ListComponentsAsync(string? search, int? subjectId, int page, int pageSize)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.AssessmentComponents
            .Where(c => subjectId == null || c.SubjectId == subjectId)
            .OrderBy(c => c.Subject!.Code).ThenBy(c => c.Id)
            .Select(c => new ComponentRow(c.Id, c.SubjectId, c.Subject!.Code, c.Subject.Name, c.Name, c.Type,
                c.MaxMarks, c.Weighting))
            .ToListAsync();
        return Paged<ComponentRow>.From(rows
            .Where(r => search.Matches(r.Name, r.SubjectCode, r.SubjectName, TypeName(r.Type)))
            .ToList(), page, pageSize);
    }

    public async Task<int> SaveAsync(SubjectInput input)
    {
        var teacherId = session.RequireTeacher();
        var v = new Validator();
        var code = v.Required("Code", input.Code, "Subject code", 20).ToUpperInvariant();
        var name = v.Required("Name", input.Name, "Name");
        var description = v.Optional("Description", input.Description, "Description", 500);
        if (input.Credits is < 1 or > 120) v.Add("Credits", "Credits must be between 1 and 120.");

        await using var db = await factory.CreateDbContextAsync();
        if (!await db.Semesters.AnyAsync(s => s.Id == input.SemesterId))
            v.Add("SemesterId", "Choose a semester.");
        if (code.Length > 0 && await db.Subjects.AnyAsync(s => s.Code == code && s.Id != input.Id))
            v.Add("Code", $"A subject with code {code} already exists.");
        v.ThrowIfAny();

        var subject = input.Id == 0
            ? new Subject { TeacherId = teacherId }
            : await db.Subjects.SingleOrDefaultAsync(s => s.Id == input.Id)
              ?? throw new UserException("Subject not found.");
        if (input.Id == 0) db.Subjects.Add(subject);

        subject.Code = code;
        subject.Name = name;
        subject.Description = description;
        subject.Credits = input.Credits;
        subject.SemesterId = input.SemesterId!.Value;
        await db.SaveFriendlyAsync();
        return subject.Id;
    }

    /// <summary>Also deletes the subject's components (cascade in the database).</summary>
    public async Task DeleteAsync(int id)
    {
        session.RequireTeacher();
        await using var db = await factory.CreateDbContextAsync();
        var subject = await db.Subjects.SingleOrDefaultAsync(s => s.Id == id)
                      ?? throw new UserException("Subject not found.");
        db.Subjects.Remove(subject);
        await db.SaveFriendlyAsync();
    }

    public async Task<int> SaveComponentAsync(ComponentInput input)
    {
        session.RequireTeacher();
        var v = new Validator();
        var name = v.Required("Name", input.Name, "Component name", 80);
        if (!Enum.IsDefined(input.Type)) v.Add("Type", "Choose a type.");
        if (input.MaxMarks <= 0 || input.MaxMarks > 10_000)
            v.Add("MaxMarks", "Maximum marks must be above 0 and at most 10000.");
        if (input.Weighting <= 0 || input.Weighting > 100)
            v.Add("Weighting", "Weighting must be above 0 and at most 100.");
        else if (decimal.Round(input.Weighting, 2) != input.Weighting)
            v.Add("Weighting", "Use at most 2 decimal places.");

        await using var db = await factory.CreateDbContextAsync();
        var item = input.Id == 0
            ? new AssessmentComponent { SubjectId = input.SubjectId }
            : await db.AssessmentComponents.SingleOrDefaultAsync(c => c.Id == input.Id)
              ?? throw new UserException("Assessment component not found.");

        var subject = await db.Subjects.Include(s => s.Components).SingleOrDefaultAsync(s => s.Id == item.SubjectId);
        if (subject is null) v.Add("SubjectId", "Choose a subject.");
        v.ThrowIfAny();

        var others = subject!.Components.Where(c => c.Id != input.Id).ToList();
        if (others.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new UserException("Name", $"{subject.Code} already has a component called {name}.");

        var left = 100 - others.Sum(c => c.Weighting);
        if (input.Weighting > left)
            throw new UserException("Weighting",
                $"Only {Number(Math.Max(0, left))}% of the weighting is left in {subject.Code}.");

        if (input.Id == 0) db.AssessmentComponents.Add(item);
        item.Name = name;
        item.Type = input.Type;
        item.MaxMarks = input.MaxMarks;
        item.Weighting = input.Weighting;
        await db.SaveFriendlyAsync();
        return item.Id;
    }

    public async Task DeleteComponentAsync(int id)
    {
        session.RequireTeacher();
        await using var db = await factory.CreateDbContextAsync();
        var item = await db.AssessmentComponents.SingleOrDefaultAsync(c => c.Id == id)
                   ?? throw new UserException("Assessment component not found.");
        db.AssessmentComponents.Remove(item);
        await db.SaveFriendlyAsync();
    }
}
