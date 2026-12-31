using Gradebook.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Services;

public record DashboardCounts(int Students, int Subjects);

public class DashboardService(IDbContextFactory<GradebookContext> factory)
{
    /// <summary>Real counts only. Marks do not exist until the next milestone.</summary>
    public async Task<DashboardCounts> GetCountsAsync(int? programmeId, int? semesterNumber, int? subjectId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var students = db.Students.Where(s => s.IsActive);
        var subjects = db.Subjects.AsQueryable();

        if (programmeId is { } programme)
        {
            students = students.Where(s => s.Semester!.ProgrammeId == programme);
            subjects = subjects.Where(s => s.Semester!.ProgrammeId == programme);
        }
        if (semesterNumber is { } number)
        {
            students = students.Where(s => s.Semester!.Number == number);
            subjects = subjects.Where(s => s.Semester!.Number == number);
        }
        if (subjectId is { } subject)
        {
            // The students of a subject are those in the subject's semester.
            subjects = subjects.Where(s => s.Id == subject);
            students = students.Where(s => db.Subjects.Any(x => x.Id == subject && x.SemesterId == s.SemesterId));
        }

        return new(await students.CountAsync(), await subjects.CountAsync());
    }
}
