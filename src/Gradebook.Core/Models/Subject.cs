namespace Gradebook.Core.Models;

public enum ComponentType { Coursework, PracticalExam, GroupCoursework, UnseenExam, Other }

public class Subject
{
    public int Id { get; set; }
    public int TeacherId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int Credits { get; set; }
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public List<AssessmentComponent> Components { get; set; } = [];
}

public class AssessmentComponent
{
    public int Id { get; set; }
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public string Name { get; set; } = "";
    public ComponentType Type { get; set; }
    public decimal MaxMarks { get; set; }
    public decimal Weighting { get; set; }
}
