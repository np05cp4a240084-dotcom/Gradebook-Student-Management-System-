using Gradebook.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Data;

public class GradebookContext(DbContextOptions<GradebookContext> options, int currentTeacherId = 0)
    : DbContext(options)
{
    /// <summary>The signed-in teacher. 0 means nobody, so no records are visible.</summary>
    public int CurrentTeacherId { get; } = currentTeacherId;

    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Programme> Programmes => Set<Programme>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<AssessmentComponent> AssessmentComponents => Set<AssessmentComponent>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        // NOCASE makes "cs101" and "CS101" count as the same value in unique indexes.
        const string noCase = "NOCASE";

        model.Entity<Teacher>(e =>
        {
            e.Property(x => x.Username).UseCollation(noCase);
            e.Property(x => x.Email).UseCollation(noCase);
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
        });

        // Global query filters: every query only returns the signed-in teacher's rows.
        model.Entity<Programme>(e =>
        {
            e.Property(x => x.Code).UseCollation(noCase);
            e.HasIndex(x => new { x.TeacherId, x.Code }).IsUnique();
            e.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.TeacherId == CurrentTeacherId);
        });

        model.Entity<Semester>(e =>
        {
            e.HasIndex(x => new { x.ProgrammeId, x.Number }).IsUnique();
            e.HasOne(x => x.Programme).WithMany(p => p.Semesters).HasForeignKey(x => x.ProgrammeId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Programme!.TeacherId == CurrentTeacherId);
        });

        model.Entity<SchoolClass>(e =>
        {
            e.ToTable("Classes");
            e.Property(x => x.Name).UseCollation(noCase);
            e.HasIndex(x => new { x.SemesterId, x.Name }).IsUnique();
            e.HasOne(x => x.Semester).WithMany(s => s.Classes).HasForeignKey(x => x.SemesterId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Semester!.Programme!.TeacherId == CurrentTeacherId);
        });

        model.Entity<Student>(e =>
        {
            e.Property(x => x.StudentNumber).UseCollation(noCase);
            e.Property(x => x.Email).UseCollation(noCase);
            e.Property(x => x.Gender).HasConversion<string>();
            e.Ignore(x => x.FullName);
            e.HasIndex(x => new { x.TeacherId, x.StudentNumber }).IsUnique();
            e.HasIndex(x => new { x.TeacherId, x.Email }).IsUnique();
            e.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
            // Restrict: a semester or class with students cannot be deleted.
            e.HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Class).WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.TeacherId == CurrentTeacherId);
        });

        model.Entity<Subject>(e =>
        {
            e.Property(x => x.Code).UseCollation(noCase);
            e.HasIndex(x => new { x.TeacherId, x.Code }).IsUnique();
            e.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.TeacherId == CurrentTeacherId);
        });

        model.Entity<AssessmentComponent>(e =>
        {
            e.Property(x => x.Name).UseCollation(noCase);
            e.Property(x => x.Type).HasConversion<string>();
            e.HasIndex(x => new { x.SubjectId, x.Name }).IsUnique();
            e.HasOne(x => x.Subject).WithMany(s => s.Components).HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Subject!.TeacherId == CurrentTeacherId);
        });
    }
}
