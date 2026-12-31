using Gradebook.Core.Data;
using Gradebook.Core.Models;
using Gradebook.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Services;

public class StudentInput
{
    public int Id { get; set; }
    public string? StudentNumber { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public Gender? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? GuardianName { get; set; }
    public string? GuardianPhone { get; set; }
    public DateOnly? EnrolledOn { get; set; }
    public byte[]? Photo { get; set; }
    public int? SemesterId { get; set; }
    public int? ClassId { get; set; }
}

public record StudentQuery(string? Search = null, int? ProgrammeId = null, int? SemesterNumber = null,
    bool? Active = null, int Page = 1, int PageSize = 10);

public record StudentRow(int Id, string StudentNumber, string FirstName, string LastName, Gender Gender,
    string Email, string Phone, string ProgrammeCode, string ProgrammeName, int SemesterNumber, bool IsActive,
    byte[]? Photo, string? PhotoContentType)
{
    public string FullName => $"{FirstName} {LastName}";
}

public class StudentService(IDbContextFactory<GradebookContext> factory, AppSession session, TimeProvider time)
{
    public const int MaxPhotoBytes = 2 * 1024 * 1024;

    public async Task<Paged<StudentRow>> ListAsync(StudentQuery q)
    {
        await using var db = await factory.CreateDbContextAsync();
        var students = db.Students.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            // Escape % and _ so they are searched for as ordinary characters.
            var text = q.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var like = $"%{text}%";
            students = students.Where(s =>
                EF.Functions.Like(s.FirstName + " " + s.LastName, like, "\\") ||
                EF.Functions.Like(s.StudentNumber, like, "\\") ||
                EF.Functions.Like(s.Semester!.Programme!.Name, like, "\\") ||
                EF.Functions.Like(s.Semester!.Programme!.Code, like, "\\"));
        }

        if (q.ProgrammeId is { } programme) students = students.Where(s => s.Semester!.ProgrammeId == programme);
        if (q.SemesterNumber is { } number) students = students.Where(s => s.Semester!.Number == number);
        if (q.Active is { } active) students = students.Where(s => s.IsActive == active);

        var total = await students.CountAsync();
        var page = Math.Clamp(q.Page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)q.PageSize)));
        var items = await students.OrderBy(s => s.StudentNumber)
            .Skip((page - 1) * q.PageSize).Take(q.PageSize)
            .Select(s => new StudentRow(s.Id, s.StudentNumber, s.FirstName, s.LastName, s.Gender, s.Email, s.Phone,
                s.Semester!.Programme!.Code, s.Semester.Programme.Name, s.Semester.Number, s.IsActive,
                s.Photo, s.PhotoContentType))
            .ToListAsync();
        return new(items, total, page, q.PageSize);
    }

    public async Task<Student?> GetAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Students.AsNoTracking()
            .Include(s => s.Semester!).ThenInclude(s => s.Programme)
            .Include(s => s.Class)
            .SingleOrDefaultAsync(s => s.Id == id);
    }

    /// <summary>Suggests STU-0001, STU-0002 and so on.</summary>
    public async Task<string> NextNumberAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var numbers = await db.Students.Select(s => s.StudentNumber).ToListAsync();
        var highest = numbers
            .Where(n => n.StartsWith("STU-", StringComparison.OrdinalIgnoreCase))
            .Select(n => int.TryParse(n[4..], out var value) ? value : 0)
            .DefaultIfEmpty(0).Max();
        return $"STU-{highest + 1:0000}";
    }

    /// <summary>Adds (Id 0) or updates a student and returns the id.</summary>
    public async Task<int> SaveAsync(StudentInput input)
    {
        var teacherId = session.RequireTeacher();
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);

        var v = new Validator();
        var number = v.Required("StudentNumber", input.StudentNumber, "Student ID", 20).ToUpperInvariant();
        var first = v.Required("FirstName", input.FirstName, "First name", 60);
        var last = v.Required("LastName", input.LastName, "Last name", 60);
        var email = v.Email("Email", input.Email);
        var phone = v.Phone("Phone", input.Phone);
        var address = v.Optional("Address", input.Address, "Address", 300);
        var guardian = v.Optional("GuardianName", input.GuardianName, "Guardian name", 100);
        var guardianPhone = v.Phone("GuardianPhone", input.GuardianPhone);
        if (input.Gender is not { } gender || !Enum.IsDefined(gender)) v.Add("Gender", "Choose a gender.");

        if (input.DateOfBirth is not { } born) v.Add("DateOfBirth", "Date of birth is required.");
        else if (born > today.AddYears(-3) || born < today.AddYears(-100))
            v.Add("DateOfBirth", "Enter a realistic date of birth.");

        if (input.EnrolledOn is not { } enrolled) v.Add("EnrolledOn", "Enrolment date is required.");
        else if (enrolled > today.AddYears(1) || enrolled <= input.DateOfBirth)
            v.Add("EnrolledOn", "Enter a realistic enrolment date.");

        string? photoType = null;
        if (input.Photo is { } photo)
        {
            photoType = ImageType(photo);
            if (photo.Length > MaxPhotoBytes) v.Add("Photo", "The picture must be 2 MB or smaller.");
            else if (photoType is null) v.Add("Photo", "Choose a JPG, PNG or WebP image.");
        }

        await using var db = await factory.CreateDbContextAsync();
        if (!await db.Semesters.AnyAsync(s => s.Id == input.SemesterId))
            v.Add("SemesterId", "Choose a semester.");
        else if (input.ClassId is not null &&
                 !await db.Classes.AnyAsync(c => c.Id == input.ClassId && c.SemesterId == input.SemesterId))
            v.Add("ClassId", "Choose a class from the selected semester.");

        if (number.Length > 0 && await db.Students.AnyAsync(s => s.StudentNumber == number && s.Id != input.Id))
            v.Add("StudentNumber", $"Student ID {number} is already used.");
        if (email.Length > 0 && await db.Students.AnyAsync(s => s.Email == email && s.Id != input.Id))
            v.Add("Email", "Another student already has this email.");
        v.ThrowIfAny();

        var student = input.Id == 0
            ? new Student { TeacherId = teacherId }
            : await db.Students.SingleOrDefaultAsync(s => s.Id == input.Id)
              ?? throw new UserException("Student not found.");
        if (input.Id == 0) db.Students.Add(student);

        student.StudentNumber = number;
        student.FirstName = first;
        student.LastName = last;
        student.Gender = input.Gender!.Value;
        student.DateOfBirth = input.DateOfBirth!.Value;
        student.Email = email;
        student.Phone = phone;
        student.Address = address;
        student.GuardianName = guardian;
        student.GuardianPhone = guardianPhone;
        student.EnrolledOn = input.EnrolledOn!.Value;
        student.SemesterId = input.SemesterId!.Value;
        student.ClassId = input.ClassId;
        student.Photo = input.Photo;
        student.PhotoContentType = photoType;
        await db.SaveFriendlyAsync();
        return student.Id;
    }

    public async Task SetActiveAsync(int id, bool active)
    {
        session.RequireTeacher();
        await using var db = await factory.CreateDbContextAsync();
        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id)
                      ?? throw new UserException("Student not found.");
        student.IsActive = active;
        await db.SaveFriendlyAsync();
    }

    public async Task DeleteAsync(int id)
    {
        session.RequireTeacher();
        await using var db = await factory.CreateDbContextAsync();
        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id)
                      ?? throw new UserException("Student not found.");
        db.Students.Remove(student);
        await db.SaveFriendlyAsync();
    }

    /// <summary>Looks at the file's first bytes, because a file name can lie.</summary>
    public static string? ImageType(byte[] data)
    {
        if (data is [0xFF, 0xD8, 0xFF, ..]) return "image/jpeg";
        if (data is [0x89, 0x50, 0x4E, 0x47, ..]) return "image/png";
        if (data is [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _,
            (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..]) return "image/webp";
        return null;
    }
}
