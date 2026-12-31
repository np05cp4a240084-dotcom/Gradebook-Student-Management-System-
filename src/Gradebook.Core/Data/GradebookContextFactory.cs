using Gradebook.Core.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Gradebook.Core.Data;

/// <summary>Creates a short-lived context for each operation, filtered to the signed-in teacher.</summary>
public class GradebookContextFactory(string databasePath, AppSession session)
    : IDbContextFactory<GradebookContext>
{
    private readonly DbContextOptions<GradebookContext> _options = Options(databasePath);

    public string DatabasePath { get; } = databasePath;

    public GradebookContext CreateDbContext() => new(_options, session.TeacherId ?? 0);

    /// <summary>Creates the database, or upgrades it to the newest tables.</summary>
    public void Migrate()
    {
        using var db = CreateDbContext();
        db.Database.Migrate();
    }

    internal static DbContextOptions<GradebookContext> Options(string path) =>
        new DbContextOptionsBuilder<GradebookContext>()
            .UseSqlite($"Data Source={path};Foreign Keys=True")
            .Options;
}

/// <summary>Used only by the "dotnet ef migrations" command.</summary>
public class DesignTimeContextFactory : IDesignTimeDbContextFactory<GradebookContext>
{
    public GradebookContext CreateDbContext(string[] args) =>
        new(GradebookContextFactory.Options("design-time.db"));
}
