using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SchoolManagment.Models;

public static class ExamWorkflowStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string UnderReview = "UnderReview";
    public const string ChangesRequested = "ChangesRequested";
    public const string Approved = "Approved";
    public const string Published = "Published";
    public const string Locked = "Locked";
    public const string Archived = "Archived";

    public static readonly string[] All =
    [
        Draft, Submitted, UnderReview, ChangesRequested, Approved, Published, Locked, Archived
    ];

    public static bool IsVisibleToStudents(string? status) =>
        string.Equals(status, Published, StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, Locked, StringComparison.OrdinalIgnoreCase);

    public static bool IsEditable(string? status) =>
        string.Equals(status, Draft, StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, ChangesRequested, StringComparison.OrdinalIgnoreCase);
}

public static class PaperLanguages
{
    public const string English = "English";
    public const string Urdu = "Urdu";
    public const string Arabic = "Arabic";
    public const string Mathematics = "Mathematics";
    public const string Mixed = "Mixed";

    public static readonly string[] All = [English, Urdu, Arabic, Mathematics, Mixed];

    public static string DefaultDirection(string? language) =>
        language is Urdu or Arabic ? "rtl" : "ltr";

    public static bool IsRtlLanguage(string? language) =>
        language is Urdu or Arabic;
}

/// <summary>Localized labels for exam paper preview/print based on paper language.</summary>
public static class PaperUiText
{
    public static string Instructions(string? language) => language switch
    {
        PaperLanguages.Arabic => "التعليمات",
        PaperLanguages.Urdu => "ہدایات",
        _ => "Instructions"
    };

    public static string Name(string? language) => language switch
    {
        PaperLanguages.Arabic => "الاسم",
        PaperLanguages.Urdu => "نام",
        _ => "Name"
    };

    public static string RollNo(string? language) => language switch
    {
        PaperLanguages.Arabic => "رقم الجلوس",
        PaperLanguages.Urdu => "رول نمبر",
        _ => "Roll No"
    };

    public static string ClassSection(string? language) => language switch
    {
        PaperLanguages.Arabic => "الصف / الشعبة",
        PaperLanguages.Urdu => "جماعت / سیکشن",
        _ => "Class/Section"
    };

    public static string Code(string? language) => language switch
    {
        PaperLanguages.Arabic => "الرمز",
        PaperLanguages.Urdu => "کوڈ",
        _ => "Code"
    };

    public static string Date(string? language) => language switch
    {
        PaperLanguages.Arabic => "التاريخ",
        PaperLanguages.Urdu => "تاریخ",
        _ => "Date"
    };

    public static string Duration(string? language) => language switch
    {
        PaperLanguages.Arabic => "المدة",
        PaperLanguages.Urdu => "مدت",
        _ => "Duration"
    };

    public static string Total(string? language) => language switch
    {
        PaperLanguages.Arabic => "المجموع",
        PaperLanguages.Urdu => "کل نمبر",
        _ => "Total"
    };

    public static string Marks(string? language) => language switch
    {
        PaperLanguages.Arabic => "درجات",
        PaperLanguages.Urdu => "نمبر",
        _ => "marks"
    };

    public static string Correct(string? language) => language switch
    {
        PaperLanguages.Arabic => "صحيح",
        PaperLanguages.Urdu => "درست",
        _ => "Correct"
    };

    public static string CorrectAnswer(string? language) => language switch
    {
        PaperLanguages.Arabic => "الإجابة الصحيحة",
        PaperLanguages.Urdu => "صحیح جواب",
        _ => "Correct answer"
    };

    public static string ModelAnswer(string? language) => language switch
    {
        PaperLanguages.Arabic => "نموذج الإجابة",
        PaperLanguages.Urdu => "نمونہ جواب",
        _ => "Model"
    };

    public static string BlankLine => "______________";

    /// <summary>
    /// e.g. Urdu:
    /// سوالات: 10
    /// ہر سوال: 1 نمبر
    /// کل نمبر: 10
    /// </summary>
    public static string SectionSummary(string? language, int questionCount, decimal marksPerQuestion, decimal totalMarks)
    {
        var per = FormatMarks(marksPerQuestion);
        var total = FormatMarks(totalMarks);

        return language switch
        {
            PaperLanguages.Urdu => $"سوالات: {questionCount}\nہر سوال: {per} نمبر\nکل نمبر: {total}",
            PaperLanguages.Arabic => $"عدد الأسئلة: {questionCount}\nكل سؤال: {per} درجة\nالمجموع: {total}",
            _ => $"Questions: {questionCount}\nEach question: {per} mark{(marksPerQuestion == 1 ? "" : "s")}\nTotal marks: {total}"
        };
    }

    public static string FormatMarks(decimal value) =>
        value == decimal.Truncate(value)
            ? decimal.Truncate(value).ToString()
            : value.ToString("0.##");
}

public static class QuestionTypes
{
    public const string MultipleChoice = "MultipleChoice";
    public const string TrueFalse = "TrueFalse";
    public const string FillInBlank = "FillInBlank";
    public const string ShortAnswer = "ShortAnswer";
    public const string LongAnswer = "LongAnswer";
    public const string Descriptive = "Descriptive";
    public const string Essay = "Essay";
    public const string Matching = "Matching";
    public const string Numerical = "Numerical";
    public const string MathProblem = "MathProblem";
    public const string Comprehension = "Comprehension";

    public static readonly string[] All =
    [
        MultipleChoice, TrueFalse, FillInBlank, ShortAnswer, LongAnswer,
        Descriptive, Essay, Matching, Numerical, MathProblem, Comprehension
    ];

    public static string DisplayName(string? type) => type switch
    {
        MultipleChoice => "Multiple Choice",
        TrueFalse => "True / False",
        FillInBlank => "Fill in the Blank",
        ShortAnswer => "Short Question",
        LongAnswer => "Long Question",
        Descriptive => "Descriptive Question",
        Essay => "Essay",
        Matching => "Matching",
        Numerical => "Numerical Question",
        MathProblem => "Mathematics Equation",
        Comprehension => "Comprehension Question",
        _ => type ?? "Question"
    };
}

/// <summary>How MCQ options are rendered on the student paper / print preview.</summary>
public static class McqOptionDisplayTypes
{
    public const string Alphabetical = "Alphabetical";
    public const string Numerical = "Numerical";
    public const string Radio = "Radio";
    public const string Checkbox = "Checkbox";

    public static readonly string[] All = [Alphabetical, Numerical, Radio, Checkbox];

    public static readonly (string Value, string Text)[] Choices =
    [
        (Alphabetical, "Alphabetical (A, B, C, D)"),
        (Numerical, "Numerical (1, 2, 3, 4)"),
        (Radio, "Radio Button"),
        (Checkbox, "Checkbox")
    ];

    public static string Normalize(string? value) =>
        All.Contains(value ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            ? All.First(v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase))
            : Alphabetical;

    public static string DisplayLabel(string? value) => Normalize(value) switch
    {
        Numerical => "Numerical",
        Radio => "Radio Button",
        Checkbox => "Checkbox",
        _ => "Alphabetical"
    };

    public static string OptionMarker(string? displayType, int indexZeroBased) =>
        Normalize(displayType) switch
        {
            Numerical => $"{indexZeroBased + 1}.",
            Alphabetical => $"{(char)('A' + indexZeroBased)}.",
            _ => string.Empty
        };

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && All.Contains(value, StringComparer.OrdinalIgnoreCase);
}

/// <summary>Layout of MCQ options on the student paper / print preview.</summary>
public static class McqOptionAlignments
{
    public const string Vertical = "Vertical";
    public const string Horizontal = "Horizontal";

    public static readonly string[] All = [Vertical, Horizontal];

    public static readonly (string Value, string Text)[] Choices =
    [
        (Vertical, "Vertical"),
        (Horizontal, "Horizontal")
    ];

    public static string Normalize(string? value) =>
        string.Equals(value, Horizontal, StringComparison.OrdinalIgnoreCase)
            ? Horizontal
            : Vertical;

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && All.Contains(value, StringComparer.OrdinalIgnoreCase);
}

public class AssessmentType
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Assessment Type")]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(50)]
    [Display(Name = "Category")]
    public string Category { get; set; } = "Examination";

    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Default Max Marks")]
    public decimal DefaultMaxMarks { get; set; } = 100;

    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Default Passing Marks")]
    public decimal DefaultPassingMarks { get; set; } = 40;

    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Default Weightage %")]
    public decimal DefaultWeightage { get; set; } = 0;

    [Display(Name = "Included in final result")]
    public bool IncludedInFinalResult { get; set; } = true;

    [Display(Name = "Display Order")]
    public int DisplayOrder { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}

public class GradeRule
{
    public int Id { get; set; }

    [Required, StringLength(10)]
    [Display(Name = "Grade")]
    public string GradeName { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Min %")]
    public decimal MinPercentage { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Max %")]
    public decimal MaxPercentage { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Grade Point")]
    public decimal GradePoint { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "Result Status")]
    public string ResultStatus { get; set; } = "Pass";

    [StringLength(100)]
    public string? Remarks { get; set; }

    [StringLength(20)]
    [Display(Name = "Badge Color")]
    public string? BadgeColor { get; set; }

    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class QuestionBankItem
{
    public int Id { get; set; }

    public int? ClassId { get; set; }
    public int? SubjectId { get; set; }

    [Required, StringLength(50)]
    public string QuestionType { get; set; } = QuestionTypes.ShortAnswer;

    [Required]
    public string QuestionText { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Language { get; set; } = PaperLanguages.English;

    [Required, StringLength(5)]
    public string TextDirection { get; set; } = "ltr";

    [Column(TypeName = "decimal(18,2)")]
    public decimal Marks { get; set; } = 1;

    [StringLength(20)]
    public string Difficulty { get; set; } = "Medium";

    [StringLength(100)]
    public string? Chapter { get; set; }

    [StringLength(100)]
    public string? Topic { get; set; }

    public string? CorrectAnswer { get; set; }
    public string? ModelAnswer { get; set; }
    public string? Explanation { get; set; }
    public string? TeacherNotes { get; set; }

    public bool IsMandatory { get; set; } = true;
    public bool IsArchived { get; set; }

    [StringLength(450)]
    public string? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [StringLength(450)]
    public string? ModifiedBy { get; set; }

    public DateTime? ModifiedAt { get; set; }

    [ForeignKey(nameof(ClassId))]
    public SchoolClass? Class { get; set; }

    [ForeignKey(nameof(SubjectId))]
    public Subject? Subject { get; set; }

    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
}

public class QuestionOption
{
    public int Id { get; set; }
    public int QuestionBankItemId { get; set; }

    [Required, StringLength(10)]
    public string OptionKey { get; set; } = "A";

    [Required]
    public string OptionText { get; set; } = string.Empty;

    public bool IsCorrect { get; set; }
    public int DisplayOrder { get; set; }

    [ForeignKey(nameof(QuestionBankItemId))]
    public QuestionBankItem? Question { get; set; }
}

public class ExamPaper
{
    public int Id { get; set; }

    [StringLength(200)]
    public string SchoolName { get; set; } = "School Management System";

    [StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    [StringLength(50)]
    public string Term { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string PaperTitle { get; set; } = string.Empty;

    [StringLength(50)]
    public string PaperCode { get; set; } = string.Empty;

    [StringLength(100)]
    public string ExaminationName { get; set; } = string.Empty;

    public int? AssessmentTypeId { get; set; }
    public int ClassId { get; set; }
    public int SubjectId { get; set; }

    [Required, StringLength(20)]
    public string Language { get; set; } = PaperLanguages.English;

    [Required, StringLength(5)]
    public string TextDirection { get; set; } = "ltr";

    public DateTime? ExaminationDate { get; set; }

    [StringLength(50)]
    public string? Duration { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalMarks { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal PassingMarks { get; set; }

    [StringLength(100)]
    public string? TeacherName { get; set; }

    public string? GeneralInstructions { get; set; }

    [Required, StringLength(30)]
    public string Status { get; set; } = ExamWorkflowStatuses.Draft;

    [StringLength(450)]
    public string? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [StringLength(450)]
    public string? ModifiedBy { get; set; }

    public DateTime? ModifiedAt { get; set; }

    [StringLength(450)]
    public string? ApprovedBy { get; set; }

    public DateTime? ApprovedAt { get; set; }

    [ForeignKey(nameof(AssessmentTypeId))]
    public AssessmentType? AssessmentType { get; set; }

    [ForeignKey(nameof(ClassId))]
    public SchoolClass? Class { get; set; }

    [ForeignKey(nameof(SubjectId))]
    public Subject? Subject { get; set; }

    public ICollection<ExamPaperSection> Sections { get; set; } = new List<ExamPaperSection>();
}

public class ExamPaperSection
{
    public int Id { get; set; }
    public int ExamPaperId { get; set; }

    [Required, StringLength(100)]
    public string Title { get; set; } = string.Empty;

    public string? Instructions { get; set; }

    [Required, StringLength(20)]
    public string Language { get; set; } = PaperLanguages.English;

    [Required, StringLength(5)]
    public string TextDirection { get; set; } = "ltr";

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalMarks { get; set; }

    public int? AttemptAnyCount { get; set; }
    public int DisplayOrder { get; set; }

    [ForeignKey(nameof(ExamPaperId))]
    public ExamPaper? Paper { get; set; }

    public ICollection<ExamPaperQuestion> Questions { get; set; } = new List<ExamPaperQuestion>();
}

public class ExamPaperQuestion
{
    public int Id { get; set; }
    public int ExamPaperSectionId { get; set; }
    public int? QuestionBankItemId { get; set; }

    public int QuestionNumber { get; set; }

    [Required, StringLength(50)]
    public string QuestionType { get; set; } = QuestionTypes.ShortAnswer;

    [Required]
    public string QuestionText { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Language { get; set; } = PaperLanguages.English;

    [Required, StringLength(5)]
    public string TextDirection { get; set; } = "ltr";

    [Column(TypeName = "decimal(18,2)")]
    public decimal Marks { get; set; } = 1;

    public string? OptionsJson { get; set; }
    public string? CorrectAnswer { get; set; }

    /// <summary>Alphabetical, Numerical, Radio, or Checkbox. Null means Alphabetical for legacy rows.</summary>
    [StringLength(20)]
    [Display(Name = "Option Display Type")]
    public string? OptionDisplayType { get; set; }

    /// <summary>Vertical or Horizontal. Null means Vertical for legacy rows.</summary>
    [StringLength(20)]
    [Display(Name = "Option Alignment")]
    public string? OptionAlignment { get; set; }

    public string? ModelAnswer { get; set; }
    public string? TeacherNotes { get; set; }

    public bool IsMandatory { get; set; } = true;
    public int DisplayOrder { get; set; }

    [ForeignKey(nameof(ExamPaperSectionId))]
    public ExamPaperSection? Section { get; set; }

    [ForeignKey(nameof(QuestionBankItemId))]
    public QuestionBankItem? BankItem { get; set; }
}

public class ExamStatusHistory
{
    public long Id { get; set; }

    [Required, StringLength(40)]
    public string EntityType { get; set; } = string.Empty;

    public int EntityId { get; set; }

    [StringLength(30)]
    public string? PreviousStatus { get; set; }

    [Required, StringLength(30)]
    public string NewStatus { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string Action { get; set; } = string.Empty;

    [StringLength(450)]
    public string? PerformedBy { get; set; }

    public string? Comments { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
