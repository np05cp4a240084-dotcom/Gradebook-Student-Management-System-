namespace Gradebook.Core.Models;

public class Programme
{
    public int Id { get; set; }
    public int TeacherId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationYears { get; set; }
    public List<Semester> Semesters { get; set; } = [];
}

public class Semester
{
    public int Id { get; set; }
    public int ProgrammeId { get; set; }
    public Programme? Programme { get; set; }
    public int Number { get; set; }
    public string AcademicYear { get; set; } = "";
    public List<SchoolClass> Classes { get; set; } = [];
}

/// <summary>A class section. Called SchoolClass because "class" is a C# keyword.</summary>
public class SchoolClass
{
    public int Id { get; set; }
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public string Name { get; set; } = "";
}
