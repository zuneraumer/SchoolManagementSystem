using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SchoolManagment.Models.ViewModels;

public class MarkAttendanceFilterViewModel
{
    [Display(Name = "Academic Year")]
    public string AcademicYear { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime AttendanceDate { get; set; } = DateTime.Today;

    [Display(Name = "Class")]
    public int? ClassId { get; set; }

    public string? Section { get; set; }

    [Display(Name = "Subject")]
    public int? SubjectId { get; set; }

    public int? SessionId { get; set; }
    public bool ExistingLoaded { get; set; }
    public bool IsSubmitted { get; set; }
    public bool IsLocked { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<MarkAttendanceStudentRow> Students { get; set; } = new();
}

public class MarkAttendanceStudentRow
{
    public int StudentId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Status { get; set; } = Models.AttendanceStatuses.Present;
    public string? Remarks { get; set; }
}

public class MarkAttendanceSaveViewModel
{
    public string AcademicYear { get; set; } = string.Empty;
    public DateTime AttendanceDate { get; set; }
    public int ClassId { get; set; }
    public string? Section { get; set; }
    public int SubjectId { get; set; }
    public bool Submit { get; set; }
    public List<MarkAttendanceStudentRow> Students { get; set; } = new();
}

public class AttendanceHistoryFilterViewModel
{
    [DataType(DataType.Date)]
    public DateTime? DateFrom { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DateTo { get; set; }

    public string? AcademicYear { get; set; }
    public int? ClassId { get; set; }
    public string? Section { get; set; }
    public int? SubjectId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<AttendanceHistoryRowViewModel> Rows { get; set; } = new();
}

public class AttendanceHistoryRowViewModel
{
    public int SessionId { get; set; }
    public DateTime AttendanceDate { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public string? Section { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int TotalStudents { get; set; }
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Late { get; set; }
    public int Leave { get; set; }
    public int HalfDay { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsLocked { get; set; }
}

public class AttendanceSessionDetailsViewModel
{
    public int SessionId { get; set; }
    public DateTime AttendanceDate { get; set; }
    public string AcademicYear { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string? Section { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public bool IsSubmitted { get; set; }
    public bool IsLocked { get; set; }
    public List<MarkAttendanceStudentRow> Students { get; set; } = new();
}

public class AttendanceReportFilterViewModel
{
    public string ReportType { get; set; } = "Daily";
    public string? AcademicYear { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DateFrom { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DateTo { get; set; }

    public int? ClassId { get; set; }
    public string? Section { get; set; }
    public int? SubjectId { get; set; }
    public int? StudentId { get; set; }
    public string? AttendanceStatus { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> Students { get; set; } = new();
    public List<AttendanceReportRowViewModel> Rows { get; set; } = new();
}

public class AttendanceReportRowViewModel
{
    public string GroupLabel { get; set; } = string.Empty;
    public string? StudentName { get; set; }
    public string? RollNumber { get; set; }
    public int WorkingDays { get; set; }
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Late { get; set; }
    public int Leave { get; set; }
    public int HalfDay { get; set; }
    public decimal AttendancePercentage { get; set; }
}
