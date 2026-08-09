using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SchoolManagment.Models.ViewModels;

public class SubjectFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Subject Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Subject Code")]
    public string? Code { get; set; }

    [StringLength(250)]
    public string? Description { get; set; }

    [Required]
    [Range(1, 1000)]
    [Display(Name = "Default Max Marks")]
    public decimal MaxMarks { get; set; } = 100;

    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    [Display(Name = "Assigned Classes")]
    public List<int> SelectedClassIds { get; set; } = new();

    public IEnumerable<SelectListItem> Classes { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> StatusOptions { get; set; } = Enumerable.Empty<SelectListItem>();
}
