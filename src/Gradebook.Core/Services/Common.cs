using Gradebook.Core.Data;
using Gradebook.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Services;

public record Paged<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
    public int PageCount => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    /// <summary>Pages a list that is already in memory.</summary>
    public static Paged<T> From(IReadOnlyList<T> all, int page, int pageSize)
    {
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(all.Count / (double)pageSize)));
        return new(all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), all.Count, page, pageSize);
    }
}

public static class AcademicYear
{
    /// <summary>A new academic year starts in September.</summary>
    public static string For(DateOnly date)
    {
        var start = date.Month >= 9 ? date.Year : date.Year - 1;
        return $"{start}/{start + 1}";
    }
}

internal static class ServiceExtensions
{
    public static int RequireTeacher(this AppSession session) =>
        session.TeacherId ?? throw new UserException("Please log in again.");

    /// <summary>Saves, turning a database rule that was broken into a friendly message.</summary>
    public static async Task SaveFriendlyAsync(this GradebookContext db)
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new UserException("The change could not be saved because it clashes with another record.");
        }
    }

    public static bool Matches(this string? search, params string[] values) =>
        string.IsNullOrWhiteSpace(search) ||
        values.Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
}
