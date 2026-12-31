using Bogus;
using Gradebook.Core.Data;
using Gradebook.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Services;

/// <summary>Fictional data for trying the app. It goes through the same services as typed data.</summary>
public class SampleDataService(IDbContextFactory<GradebookContext> factory, ProgrammeService programmes,
    StudentService students, SubjectService subjects, TimeProvider time)
{
    public const int StudentCount = 32;

    public async Task<bool> IsWorkspaceEmptyAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return !await db.Programmes.AnyAsync() && !await db.Students.AnyAsync() && !await db.Subjects.AnyAsync();
    }

    public async Task LoadAsync()
    {
        if (!await IsWorkspaceEmptyAsync())
            throw new UserException("Sample data can only be loaded into an empty workspace.");

        await programmes.SaveProgrammeAsync(new(0, "CS", "Computer Science", "Software, algorithms and systems.", 3));
        await programmes.SaveProgrammeAsync(new(0, "IT", "Information Technology", "Networks, databases and support.", 3));
        var tree = await programmes.GetTreeAsync();
        Semester Semester(string code, int number) =>
            tree.Single(p => p.Code == code).Semesters.Single(s => s.Number == number);

        // Classes in the first three semesters of each programme.
        var places = new List<(int SemesterId, int ClassId)>();
        foreach (var code in new[] { "CS", "IT" })
        foreach (var number in new[] { 1, 2, 3 })
        foreach (var name in number == 1 ? new[] { "Class A", "Class B" } : ["Class A"])
        {
            var semesterId = Semester(code, number).Id;
            places.Add((semesterId, await programmes.SaveClassAsync(new(0, semesterId, name))));
        }

        await AddSubjectAsync("CS101", "Programming Fundamentals", Semester("CS", 1).Id,
            ("Coursework", ComponentType.Coursework, 100, 40), ("Final exam", ComponentType.UnseenExam, 100, 60));
        await AddSubjectAsync("CS102", "Computer Systems", Semester("CS", 1).Id,
            ("Lab test", ComponentType.PracticalExam, 50, 30), ("Group project", ComponentType.GroupCoursework, 100, 20),
            ("Final exam", ComponentType.UnseenExam, 100, 50));
        // Left incomplete on purpose (80%).
        await AddSubjectAsync("CS201", "Data Structures and Algorithms", Semester("CS", 3).Id,
            ("Coursework", ComponentType.Coursework, 100, 30), ("Final exam", ComponentType.UnseenExam, 100, 50));
        await AddSubjectAsync("IT101", "Networking Basics", Semester("IT", 1).Id,
            ("Practical exam", ComponentType.PracticalExam, 50, 50), ("Final exam", ComponentType.UnseenExam, 100, 50));
        await AddSubjectAsync("IT102", "Web Technologies", Semester("IT", 2).Id,
            ("Website coursework", ComponentType.Coursework, 100, 60), ("Final exam", ComponentType.UnseenExam, 100, 40));
        await AddSubjectAsync("IT201", "Database Systems", Semester("IT", 3).Id,
            ("Design report", ComponentType.Coursework, 100, 25), ("Group build", ComponentType.GroupCoursework, 100, 25),
            ("Final exam", ComponentType.UnseenExam, 100, 50));

        // A fixed seed gives the same students every time.
        var fake = new Faker { Random = new Randomizer(2026) };
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var startYear = today.Month >= 9 ? today.Year : today.Year - 1;
        var emails = new HashSet<string>();

        for (var i = 0; i < StudentCount; i++)
        {
            var gender = i % 2 == 0 ? Gender.Female : Gender.Male;
            var bogus = gender == Gender.Female ? Bogus.DataSets.Name.Gender.Female : Bogus.DataSets.Name.Gender.Male;
            var first = fake.Name.FirstName(bogus);
            var last = fake.Name.LastName(bogus);
            var local = new string($"{first}.{last}".ToLowerInvariant().Where(c => char.IsAsciiLetter(c) || c == '.').ToArray());
            var email = $"{local}@northfield.example";
            if (!emails.Add(email)) email = $"{local}{i}@northfield.example";
            var place = places[i % places.Count];

            var id = await students.SaveAsync(new StudentInput
            {
                StudentNumber = $"STU-{i + 1:0000}",
                FirstName = first,
                LastName = last,
                Gender = gender,
                DateOfBirth = new DateOnly(startYear - fake.Random.Int(18, 22), fake.Random.Int(1, 12), fake.Random.Int(1, 28)),
                Email = email,
                Phone = $"202-555-01{i:00}",
                Address = $"{fake.Address.StreetAddress()}, Northfield",
                GuardianName = $"{fake.Name.FirstName()} {last}",
                GuardianPhone = $"202-555-01{i + 50:00}",
                EnrolledOn = new DateOnly(startYear, 9, 1),
                SemesterId = place.SemesterId,
                ClassId = place.ClassId
            });
            if (i % 11 == 10) await students.SetActiveAsync(id, false);
        }
    }

    private async Task AddSubjectAsync(string code, string name, int semesterId,
        params (string Name, ComponentType Type, int Max, int Weighting)[] components)
    {
        var id = await subjects.SaveAsync(new(0, code, name, $"Core subject: {name.ToLowerInvariant()}.", 15, semesterId));
        foreach (var c in components)
            await subjects.SaveComponentAsync(new(0, id, c.Name, c.Type, c.Max, c.Weighting));
    }
}
