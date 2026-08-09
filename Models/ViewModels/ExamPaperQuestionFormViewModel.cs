using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SchoolManagment.Models.ViewModels;

public class ExamPaperQuestionFormViewModel
{
    public int PaperId { get; set; }
    public int SectionId { get; set; }
    public int? QuestionId { get; set; }

    [Required(ErrorMessage = "Question is required.")]
    [Display(Name = "Question")]
    public string QuestionText { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Type")]
    public string QuestionType { get; set; } = QuestionTypes.ShortAnswer;

    [Required]
    [Range(0.01, 1000, ErrorMessage = "Marks must be greater than zero.")]
    [Display(Name = "Marks")]
    public decimal Marks { get; set; } = 1;

    /// <summary>0–3 index of the correct option for MultipleChoice.</summary>
    [Display(Name = "Correct Answer")]
    public int? CorrectOptionIndex { get; set; }

    [Display(Name = "Option Display Type")]
    public string OptionDisplayType { get; set; } = McqOptionDisplayTypes.Alphabetical;

    [Display(Name = "Option Alignment")]
    public string OptionAlignment { get; set; } = McqOptionAlignments.Vertical;

    public List<ExamPaperQuestionOptionViewModel> Options { get; set; } =
    [
        new() { OptionKey = "A", DisplayOrder = 1 },
        new() { OptionKey = "B", DisplayOrder = 2 },
        new() { OptionKey = "C", DisplayOrder = 3 },
        new() { OptionKey = "D", DisplayOrder = 4 }
    ];

    public bool IsMultipleChoice =>
        string.Equals(QuestionType, QuestionTypes.MultipleChoice, StringComparison.OrdinalIgnoreCase);
}

public class ExamPaperQuestionOptionViewModel
{
    public string OptionKey { get; set; } = "A";

    [Display(Name = "Option")]
    public string OptionText { get; set; } = string.Empty;

    public int DisplayOrder { get; set; }
    public bool IsCorrect { get; set; }
}

public static class ExamPaperQuestionOptionsSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(IEnumerable<ExamPaperQuestionOptionViewModel> options) =>
        JsonSerializer.Serialize(options.Select(o => new
        {
            o.OptionKey,
            o.OptionText,
            o.IsCorrect,
            o.DisplayOrder
        }), JsonOptions);

    public static List<ExamPaperQuestionOptionViewModel> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return
            [
                new() { OptionKey = "A", DisplayOrder = 1 },
                new() { OptionKey = "B", DisplayOrder = 2 },
                new() { OptionKey = "C", DisplayOrder = 3 },
                new() { OptionKey = "D", DisplayOrder = 4 }
            ];
        }

        try
        {
            var items = JsonSerializer.Deserialize<List<ExamPaperQuestionOptionViewModel>>(json, JsonOptions)
                ?? [];
            EnsureFourOptions(items);
            return items;
        }
        catch (JsonException)
        {
            return
            [
                new() { OptionKey = "A", DisplayOrder = 1 },
                new() { OptionKey = "B", DisplayOrder = 2 },
                new() { OptionKey = "C", DisplayOrder = 3 },
                new() { OptionKey = "D", DisplayOrder = 4 }
            ];
        }
    }

    public static void EnsureFourOptions(List<ExamPaperQuestionOptionViewModel> options)
    {
        var keys = new[] { "A", "B", "C", "D" };
        for (var i = 0; i < 4; i++)
        {
            if (options.Count <= i)
            {
                options.Add(new ExamPaperQuestionOptionViewModel
                {
                    OptionKey = keys[i],
                    DisplayOrder = i + 1
                });
            }
            else
            {
                options[i].OptionKey = keys[i];
                options[i].DisplayOrder = i + 1;
            }
        }

        while (options.Count > 4)
        {
            options.RemoveAt(options.Count - 1);
        }
    }
}
