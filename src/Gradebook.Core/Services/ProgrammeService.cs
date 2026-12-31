using Gradebook.Core.Data;
using Gradebook.Core.Models;
using Gradebook.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Services;

public record ProgrammeInput(int Id, string? Code, string? Name, string? Description, int DurationYears);
public record SemesterInput(int Id, int ProgrammeId, int Number, string? AcademicYear);
public record ClassInput(int Id, int SemesterId, string? Name);

public record ProgrammeRow(int Id, string Code, string Name, string Description, int DurationYears,
    int Semesters, int Enrolled);
public record SemesterRow(int Id, int ProgrammeId, string ProgrammeCode, string ProgrammeName, int Number,
    string AcademicYear, int Classes, int Subjects, int Students);
public record ClassRow(int Id, int SemesterId, int ProgrammeId, string Name, string ProgrammeCode,
    string ProgrammeName, int SemesterNumber, int Students);

/// <summary>Programmes, their semesters and their classes.</summary>
public class ProgrammeService(IDbContextFactory<GradebookContext> factory, AppSession session, TimeProvider time)
{
    public const int MaxYears = 8;

    /// <summary>Every programme with its semesters and classes, for dropdown lists.</summary>
    public async Task<List<Programme>> GetTreeAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var programmes = await db.Programmes.AsNoTracking()
            .Include(p => p.Semesters).ThenInclude(s => s.Classes)
            .OrderBy(p => p.Code).ToListAsync();
        foreach (var p in programmes)
        {
            p.Semesters = p.Semesters.OrderBy(s => s.Number).ToList();
            foreach (var s in p.Semesters) s.Classes = s.Classes.OrderBy(c => c.Name).ToList();
        }
        return programmes;
    }

    public async Task<Paged<ProgrammeRow>> ListProgrammesAsync(string? search, int page, int pageSize)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.Programmes.OrderBy(p => p.Code)
            .Select(p => new ProgrammeRow(p.Id, p.Code, p.Name, p.Description, p.DurationYears,
                p.Semesters.Count,
                db.Students.Count(s => s.IsActive && s.Semester!.ProgrammeId == p.Id)))
            .ToListAsync();
        return Paged<ProgrammeRow>.From(
            rows.Where(r => search.Matches(r.Code, r.Name, r.Description)).ToList(), page, pageSize);
    }

    public async Task<Paged<SemesterRow>> ListSemestersAsync(string? search, int? programmeId, int page, int pageSize)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.Semesters
            .Where(s => programmeId == null || s.ProgrammeId == programmeId)
            .OrderBy(s => s.Programme!.Code).ThenBy(s => s.Number)
            .Select(s => new SemesterRow(s.Id, s.ProgrammeId, s.Programme!.Code, s.Programme.Name, s.Number,
                s.AcademicYear, s.Classes.Count,
                db.Subjects.Count(x => x.SemesterId == s.Id),
                db.Students.Count(x => x.SemesterId == s.Id)))
            .ToListAsync();
        return Paged<SemesterRow>.From(rows
            .Where(r => search.Matches($"Semester {r.Number}", r.ProgrammeCode, r.ProgrammeName, r.AcademicYear))
            .ToList(), page, pageSize);
    }

    public async Task<Paged<ClassRow>> ListClassesAsync(string? search, int? programmeId, int page, int pageSize)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.Classes
            .Where(c => programmeId == null || c.Semester!.ProgrammeId == programmeId)
            .OrderBy(c => c.Semester!.Programme!.Code).ThenBy(c => c.Semester!.Number).ThenBy(c => c.Name)
            .Select(c => new ClassRow(c.Id, c.SemesterId, c.Semester!.ProgrammeId, c.Name,
                c.Semester.Programme!.Code, c.Semester.Programme.Name, c.Semester.Number,
                db.Students.Count(s => s.ClassId == c.Id)))
            .ToListAsync();
        return Paged<ClassRow>.From(rows
            .Where(r => search.Matches(r.Name, r.ProgrammeCode, r.ProgrammeName, $"Semester {r.SemesterNumber}"))
            .ToList(), page, pageSize);
    }

    public async Task<int> SaveProgrammeAsync(ProgrammeInput input)
    {
        var teacherId = session.RequireTeacher();
        var v = new Validator();
        var code = v.Required("Code", input.Code, "Programme ID", 20).ToUpperInvariant();
        var name = v.Required("Name", input.Name, "Name");
        var description = v.Optional("Description", input.Description, "Description", 500);
        if (input.DurationYears is < 1 or > MaxYears)
            v.Add("DurationYears", $"Duration must be between 1 and {MaxYears} years.");
        v.ThrowIfAny();

        await using var db = await factory.CreateDbContextAsync();
        if (await db.Programmes.AnyAsync(p => p.Code == code && p.Id != input.Id))
            throw new UserException("Code", $"A programme with ID {code} already exists.");

        var programme = input.Id == 0
            ? new Programme { TeacherId = teacherId }
            : await db.Programmes.Include(p => p.Semesters).SingleOrDefaultAsync(p => p.Id == input.Id)
              ?? throw new UserException("Programme not found.");
        if (input.Id == 0) db.Programmes.Add(programme);

        // Two semesters for each year. When the duration shrinks, only empty semesters may go.
        var wanted = input.DurationYears * 2;
        if (input.Id != 0 && input.DurationYears < programme.DurationYears)
        {
            var extra = programme.Semesters.Where(s => s.Number > wanted).ToList();
            var ids = extra.Select(s => s.Id).ToList();
            if (await db.Students.AnyAsync(s => ids.Contains(s.SemesterId)) ||
                await db.Subjects.AnyAsync(s => ids.Contains(s.SemesterId)))
                throw new UserException("DurationYears",
                    "A later semester still has students or subjects, so the duration cannot be reduced.");
            db.Semesters.RemoveRange(extra);
        }

        if (input.Id == 0 || input.DurationYears > programme.DurationYears)
        {
            var year = AcademicYear.For(DateOnly.FromDateTime(time.GetLocalNow().DateTime));
            var existing = programme.Semesters.Select(s => s.Number).ToHashSet();
            for (var number = 1; number <= wanted; number++)
                if (!existing.Contains(number))
                    programme.Semesters.Add(new Semester { Number = number, AcademicYear = year });
        }

        programme.Code = code;
        programme.Name = name;
        programme.Description = description;
        programme.DurationYears = input.DurationYears;
        await db.SaveFriendlyAsync();
        return programme.Id;
    }

    public async Task<int> SaveSemesterAsync(SemesterInput input)
    {
        session.RequireTeacher();
        var v = new Validator();
        if (input.Number is < 1 or > 20) v.Add("Number", "Semester number must be between 1 and 20.");
        var year = v.Required("AcademicYear", input.AcademicYear, "Academic year", 9);
        if (year.Length > 0 && !IsAcademicYear(year))
            v.Add("AcademicYear", "Use the form 2026/2027.");

        await using var db = await factory.CreateDbContextAsync();
        var semester = input.Id == 0
            ? new Semester { ProgrammeId = input.ProgrammeId }
            : await db.Semesters.SingleOrDefaultAsync(s => s.Id == input.Id)
              ?? throw new UserException("Semester not found.");

        // The query filter means another teacher's programme is "not found".
        if (!await db.Programmes.AnyAsync(p => p.Id == semester.ProgrammeId))
            v.Add("ProgrammeId", "Choose a programme.");
        v.ThrowIfAny();

        if (await db.Semesters.AnyAsync(s =>
                s.ProgrammeId == semester.ProgrammeId && s.Number == input.Number && s.Id != input.Id))
            throw new UserException("Number", $"This programme already has semester {input.Number}.");

        if (input.Id == 0) db.Semesters.Add(semester);
        semester.Number = input.Number;
        semester.AcademicYear = year;
        await db.SaveFriendlyAsync();
        return semester.Id;
    }

    private static bool IsAcademicYear(string text) =>
        text.Length == 9 && text[4] == '/' && int.TryParse(text[..4], out var from) &&
        int.TryParse(text[5..], out var to) && to == from + 1;

    public async Task<int> SaveClassAsync(ClassInput input)
    {
        session.RequireTeacher();
        var v = new Validator();
        var name = v.Required("Name", input.Name, "Class name", 50);

        await using var db = await factory.CreateDbContextAsync();
        if (!await db.Semesters.AnyAsync(s => s.Id == input.SemesterId))
            v.Add("SemesterId", "Choose a semester.");
        v.ThrowIfAny();

        var item = input.Id == 0
            ? new SchoolClass { SemesterId = input.SemesterId }
            : await db.Classes.SingleOrDefaultAsync(c => c.Id == input.Id)
              ?? throw new UserException("Class not found.");

        if (item.SemesterId != input.SemesterId && await db.Students.AnyAsync(s => s.ClassId == item.Id))
            throw new UserException("SemesterId", "This class has students, so it cannot move to another semester.");
        if (await db.Classes.AnyAsync(c => c.SemesterId == input.SemesterId && c.Name == name && c.Id != input.Id))
            throw new UserException("Name", $"That semester already has a class called {name}.");

        if (input.Id == 0) db.Classes.Add(item);
        item.SemesterId = input.SemesterId;
        item.Name = name;
        await db.SaveFriendlyAsync();
        return item.Id;
    }

    public async Task DeleteProgrammeAsync(int id)
    {
        session.RequireTeacher();
        await using var db = await factory.CreateDbContextAsync();
        var programme = await db.Programmes.SingleOrDefaultAsync(p => p.Id == id)
                        ?? throw new UserException("Programme not found.");
        BlockIfUsed($"programme {programme.Code}",
            await db.Students.CountAsync(s => s.Semester!.ProgrammeId == id),
            await db.Subjects.CountAsync(s => s.Semester!.ProgrammeId == id));
        db.Programmes.Remove(programme);
        await db.SaveFriendlyAsync();
    }

    public async Task DeleteSemesterAsync(int id)
    {
        session.RequireTeacher();
        await using var db = await factory.CreateDbContextAsync();
        var semester = await db.Semesters.SingleOrDefaultAsync(s => s.Id == id)
                       ?? throw new UserException("Semester not found.");
        BlockIfUsed($"semester {semester.Number}",
            await db.Students.CountAsync(s => s.SemesterId == id),
            await db.Subjects.CountAsync(s => s.SemesterId == id));
        db.Semesters.Remove(semester);
        await db.SaveFriendlyAsync();
    }

    public async Task DeleteClassAsync(int id)
    {
        session.RequireTeacher();
        await using var db = await factory.CreateDbContextAsync();
        var item = await db.Classes.SingleOrDefaultAsync(c => c.Id == id)
                   ?? throw new UserException("Class not found.");
        BlockIfUsed($"class {item.Name}", await db.Students.CountAsync(s => s.ClassId == id), 0);
        db.Classes.Remove(item);
        await db.SaveFriendlyAsync();
    }

    private static void BlockIfUsed(string what, int students, int subjects)
    {
        if (students == 0 && subjects == 0) return;
        var parts = new List<string>();
        if (students > 0) parts.Add(students == 1 ? "1 student" : $"{students} students");
        if (subjects > 0) parts.Add(subjects == 1 ? "1 subject" : $"{subjects} subjects");
        throw new UserException(
            $"Cannot delete {what}: it still has {string.Join(" and ", parts)}. Move or delete them first.");
    }
}
