using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SchoolManagment.Models.ViewModels;

public class MarkFormViewModel
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Class")]
    public int ClassId { get; set; }

    [Required]
    [Display(Name = "Subject")]
    public int SubjectId { get; set; }

    [Required]
    [Display(Name = "Student")]
    public int StudentId { get; set; }

    [Required]
    [Display(Name = "Assessment")]
    public int AssessmentId { get; set; }

    [Required]
    [Range(0, 1000)]
    [Display(Name = "Obtained Marks")]
    public decimal ObtainedMarks { get; set; }

    [Display(Name = "Absent")]
    public bool IsAbsent { get; set; }

    [Display(Name = "Exempted")]
    public bool IsExempted { get; set; }

    [Display(Name = "Not Applicable")]
    public bool IsNotApplicable { get; set; }

    [StringLength(250)]
    public string? Remarks { get; set; }

    [StringLength(250)]
    [Display(Name = "Teacher Comments")]
    public string? TeacherComments { get; set; }

    public decimal? MaxMarks { get; set; }
    public decimal? Percentage { get; set; }
    public string? Grade { get; set; }

    public IEnumerable<SelectListItem> Classes { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Subjects { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Students { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Assessments { get; set; } = Enumerable.Empty<SelectListItem>();
}
