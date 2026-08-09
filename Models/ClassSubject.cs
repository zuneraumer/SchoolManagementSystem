namespace SchoolManagment.Models;

public class ClassSubject
{
    public int ClassId { get; set; }
    public int SubjectId { get; set; }

    public SchoolClass? Class { get; set; }
    public Subject? Subject { get; set; }
}
