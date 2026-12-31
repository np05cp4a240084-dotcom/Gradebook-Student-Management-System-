namespace Gradebook.Core.Models;

public enum Gender { Female, Male, Other }

public class Student
{
    public int Id { get; set; }
    public int TeacherId { get; set; }
    public string StudentNumber { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public Gender Gender { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string GuardianName { get; set; } = "";
    public string GuardianPhone { get; set; } = "";
    public DateOnly EnrolledOn { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[]? Photo { get; set; }
    public string? PhotoContentType { get; set; }

    // The programme is not stored here: it comes from the semester.
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public int? ClassId { get; set; }
    public SchoolClass? Class { get; set; }

    public string FullName => $"{FirstName} {LastName}";
}
