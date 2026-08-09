using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services.Exam;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class ExamPapersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IExamAuditService _audit;

    public ExamPapersController(ApplicationDbContext context, IExamAuditService audit)
    {
        _context = context;
        _audit = audit;
    }

    public async Task<IActionResult> Index(int? classId, string? status, string? language)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(), "Id", "Name", classId);
        ViewBag.Statuses = new SelectList(ExamWorkflowStatuses.All, status);
        ViewBag.Languages = new SelectList(PaperLanguages.All, language);
        ViewBag.SelectedClassId = classId;

        var query = _context.ExamPapers
            .Include(p => p.Class)
            .Include(p => p.Subject)
            .Include(p => p.AssessmentType)
            .AsQueryable();

        if (classId.HasValue)
        {
            query = query.Where(p => p.ClassId == classId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(p => p.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            query = query.Where(p => p.Language == language);
        }

        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Take(200)
            .ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Create()
    {
        var model = new ExamPaper
        {
            SchoolName = "School Management System",
            Language = PaperLanguages.English,
            TextDirection = "ltr",
            Status = ExamWorkflowStatuses.Draft,
            ExaminationDate = DateTime.Today,
            TotalMarks = 100,
            PassingMarks = 40
        };
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ExamPaper model)
    {
        NormalizePaper(model);
        await ValidatePaperAsync(model);
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        model.CreatedBy = User.Identity?.Name;
        model.CreatedAt = DateTime.UtcNow;
        model.Status = ExamWorkflowStatuses.Draft;
        _context.ExamPapers.Add(model);
        await _context.SaveChangesAsync();

        await _audit.LogAsync("ExamPaper", model.Id, "Created", null, model.Status, User.Identity?.Name);
        TempData["Success"] = "Examination paper created as draft.";
        return RedirectToAction(nameof(Edit), new { id = model.Id });
    }

    public async Task<IActionResult> Edit(int id, int? editQuestionId = null)
    {
        var paper = await _context.ExamPapers
            .Include(p => p.Sections.OrderBy(s => s.DisplayOrder))
                .ThenInclude(s => s.Questions.OrderBy(q => q.DisplayOrder))
            .FirstOrDefaultAsync(p => p.Id == id);
        if (paper is null)
        {
            return NotFound();
        }

        await PopulateLookupsAsync(paper);
        ViewBag.QuestionForm = BuildQuestionForm(paper, editQuestionId);
        return View(paper);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ExamPaper model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var existing = await _context.ExamPapers.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        if (!ExamWorkflowStatuses.IsEditable(existing.Status)
            && existing.Status != ExamWorkflowStatuses.Submitted
            && existing.Status != ExamWorkflowStatuses.UnderReview)
        {
            TempData["Error"] = $"Paper is {existing.Status} and cannot be edited. Reopen it first.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        NormalizePaper(model);
        await ValidatePaperAsync(model, id);
        if (!ModelState.IsValid)
        {
            model.Sections = existing.Sections;
            await PopulateLookupsAsync(model);
            return View(model);
        }

        existing.SchoolName = model.SchoolName;
        existing.AcademicYear = model.AcademicYear;
        existing.Term = model.Term;
        existing.PaperTitle = model.PaperTitle;
        existing.PaperCode = model.PaperCode;
        existing.ExaminationName = model.ExaminationName;
        existing.AssessmentTypeId = model.AssessmentTypeId;
        existing.ClassId = model.ClassId;
        existing.SubjectId = model.SubjectId;
        existing.Language = model.Language;
        existing.TextDirection = model.TextDirection;
        existing.ExaminationDate = model.ExaminationDate;
        existing.Duration = model.Duration;
        existing.TotalMarks = model.TotalMarks;
        existing.PassingMarks = model.PassingMarks;
        existing.TeacherName = model.TeacherName;
        existing.GeneralInstructions = model.GeneralInstructions;
        existing.ModifiedBy = User.Identity?.Name;
        existing.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _audit.LogAsync("ExamPaper", id, "Edited", existing.Status, existing.Status, User.Identity?.Name);
        TempData["Success"] = "Paper updated.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSection(int id, string title, string? instructions)
    {
        var paper = await _context.ExamPapers
            .Include(p => p.Sections)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (paper is null)
        {
            return NotFound();
        }

        if (!ExamWorkflowStatuses.IsEditable(paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var order = paper.Sections.Count == 0 ? 1 : paper.Sections.Max(s => s.DisplayOrder) + 1;
        paper.Sections.Add(new ExamPaperSection
        {
            Title = string.IsNullOrWhiteSpace(title) ? $"Section {order}" : title.Trim(),
            Instructions = instructions,
            Language = paper.Language,
            TextDirection = paper.TextDirection,
            DisplayOrder = order
        });
        paper.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["Success"] = "Section added.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSection(int id, int sectionId, string title, string? instructions)
    {
        var paper = await _context.ExamPapers.FindAsync(id);
        if (paper is null)
        {
            return NotFound();
        }

        if (!ExamWorkflowStatuses.IsEditable(paper.Status)
            && paper.Status != ExamWorkflowStatuses.Submitted
            && paper.Status != ExamWorkflowStatuses.UnderReview)
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var section = await _context.ExamPaperSections
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.ExamPaperId == id);
        if (section is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            TempData["Error"] = "Section title is required.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        section.Title = title.Trim();
        section.Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim();
        paper.ModifiedAt = DateTime.UtcNow;
        paper.ModifiedBy = User.Identity?.Name;
        await _context.SaveChangesAsync();
        TempData["Success"] = "Section updated.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddQuestion(ExamPaperQuestionFormViewModel model)
    {
        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        NormalizeMcqOptions(model);

        var paper = await _context.ExamPapers.FindAsync(model.PaperId);
        if (paper is null)
        {
            return NotFound();
        }

        if (!ExamWorkflowStatuses.IsEditable(paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id = model.PaperId });
        }

        var section = await _context.ExamPaperSections
            .Include(s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == model.SectionId && s.ExamPaperId == model.PaperId);
        if (section is null)
        {
            return NotFound();
        }

        ValidateQuestionForm(model);
        if (!ModelState.IsValid)
        {
            return await EditWithQuestionFormAsync(model.PaperId, model);
        }

        var number = section.Questions.Count == 0 ? 1 : section.Questions.Max(q => q.QuestionNumber) + 1;
        var question = new ExamPaperQuestion
        {
            QuestionNumber = number,
            QuestionType = model.QuestionType,
            QuestionText = model.QuestionText.Trim(),
            Language = section.Language,
            TextDirection = section.TextDirection,
            Marks = model.Marks,
            DisplayOrder = number,
            IsMandatory = true
        };
        ApplyMcqFields(question, model);

        section.Questions.Add(question);
        section.TotalMarks = section.Questions.Sum(q => q.Marks);
        paper.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        await RecalculatePaperTotalAsync(model.PaperId);
        TempData["Success"] = "Question added.";
        return RedirectToAction(nameof(Edit), new { id = model.PaperId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditQuestion(ExamPaperQuestionFormViewModel model)
    {
        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        NormalizeMcqOptions(model);

        if (!model.QuestionId.HasValue)
        {
            return BadRequest();
        }

        var question = await _context.ExamPaperQuestions
            .Include(q => q.Section)!.ThenInclude(s => s!.Paper)
            .Include(q => q.Section)!.ThenInclude(s => s!.Questions)
            .FirstOrDefaultAsync(q => q.Id == model.QuestionId.Value);
        if (question?.Section?.Paper is null || question.Section.ExamPaperId != model.PaperId)
        {
            return NotFound();
        }

        if (!ExamWorkflowStatuses.IsEditable(question.Section.Paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id = model.PaperId });
        }

        ValidateQuestionForm(model);
        if (!ModelState.IsValid)
        {
            return await EditWithQuestionFormAsync(model.PaperId, model);
        }

        question.QuestionText = model.QuestionText.Trim();
        question.QuestionType = model.QuestionType;
        question.Marks = model.Marks;
        ApplyMcqFields(question, model);

        question.Section.TotalMarks = question.Section.Questions.Sum(q => q.Marks);
        question.Section.Paper.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        await RecalculatePaperTotalAsync(model.PaperId);
        TempData["Success"] = "Question updated.";
        return RedirectToAction(nameof(Edit), new { id = model.PaperId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQuestion(int id, int questionId)
    {
        var question = await _context.ExamPaperQuestions
            .Include(q => q.Section)!.ThenInclude(s => s!.Paper)
            .FirstOrDefaultAsync(q => q.Id == questionId);
        if (question?.Section?.Paper is null || question.Section.ExamPaperId != id)
        {
            return NotFound();
        }

        if (!ExamWorkflowStatuses.IsEditable(question.Section.Paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var sectionId = question.ExamPaperSectionId;
        // Options live in OptionsJson on the same row — removed with the question (hard delete).
        question.OptionsJson = null;
        question.CorrectAnswer = null;
        question.OptionDisplayType = null;
        question.OptionAlignment = null;
        _context.ExamPaperQuestions.Remove(question);
        await _context.SaveChangesAsync();

        var section = await _context.ExamPaperSections
            .Include(s => s.Questions)
            .FirstAsync(s => s.Id == sectionId);
        section.TotalMarks = section.Questions.Sum(q => q.Marks);
        await _context.SaveChangesAsync();
        await RecalculatePaperTotalAsync(id);

        TempData["Success"] = "Question removed.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    public async Task<IActionResult> Preview(int id, bool answerKey = false)
    {
        var paper = await LoadPaperAsync(id);
        if (paper is null)
        {
            return NotFound();
        }

        ViewBag.AnswerKey = answerKey;
        return View(paper);
    }

    public async Task<IActionResult> Print(int id, bool answerKey = false)
    {
        var paper = await LoadPaperAsync(id);
        if (paper is null)
        {
            return NotFound();
        }

        ViewBag.AnswerKey = answerKey;
        return View(paper);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicate(int id)
    {
        var source = await LoadPaperAsync(id);
        if (source is null)
        {
            return NotFound();
        }

        var copy = new ExamPaper
        {
            SchoolName = source.SchoolName,
            AcademicYear = source.AcademicYear,
            Term = source.Term,
            PaperTitle = source.PaperTitle + " (Copy)",
            PaperCode = string.IsNullOrWhiteSpace(source.PaperCode) ? string.Empty : source.PaperCode + "-COPY",
            ExaminationName = source.ExaminationName,
            AssessmentTypeId = source.AssessmentTypeId,
            ClassId = source.ClassId,
            SubjectId = source.SubjectId,
            Language = source.Language,
            TextDirection = source.TextDirection,
            ExaminationDate = source.ExaminationDate,
            Duration = source.Duration,
            TotalMarks = source.TotalMarks,
            PassingMarks = source.PassingMarks,
            TeacherName = source.TeacherName,
            GeneralInstructions = source.GeneralInstructions,
            Status = ExamWorkflowStatuses.Draft,
            CreatedBy = User.Identity?.Name,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var section in source.Sections.OrderBy(s => s.DisplayOrder))
        {
            var newSection = new ExamPaperSection
            {
                Title = section.Title,
                Instructions = section.Instructions,
                Language = section.Language,
                TextDirection = section.TextDirection,
                TotalMarks = section.TotalMarks,
                AttemptAnyCount = section.AttemptAnyCount,
                DisplayOrder = section.DisplayOrder
            };

            foreach (var q in section.Questions.OrderBy(x => x.DisplayOrder))
            {
                newSection.Questions.Add(new ExamPaperQuestion
                {
                    QuestionNumber = q.QuestionNumber,
                    QuestionType = q.QuestionType,
                    QuestionText = q.QuestionText,
                    Language = q.Language,
                    TextDirection = q.TextDirection,
                    Marks = q.Marks,
                    OptionsJson = q.OptionsJson,
                    CorrectAnswer = q.CorrectAnswer,
                    OptionDisplayType = q.OptionDisplayType,
                    OptionAlignment = q.OptionAlignment,
                    ModelAnswer = q.ModelAnswer,
                    TeacherNotes = q.TeacherNotes,
                    IsMandatory = q.IsMandatory,
                    DisplayOrder = q.DisplayOrder,
                    QuestionBankItemId = q.QuestionBankItemId
                });
            }

            copy.Sections.Add(newSection);
        }

        _context.ExamPapers.Add(copy);
        await _context.SaveChangesAsync();
        await _audit.LogAsync("ExamPaper", copy.Id, "Duplicated", null, copy.Status, User.Identity?.Name,
            $"Duplicated from paper #{id}");
        TempData["Success"] = "Paper duplicated as draft.";
        return RedirectToAction(nameof(Edit), new { id = copy.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, string actionName)
    {
        var paper = await _context.ExamPapers.FindAsync(id);
        if (paper is null)
        {
            return NotFound();
        }

        var previous = paper.Status;
        var next = actionName switch
        {
            "Submit" when ExamWorkflowStatuses.IsEditable(previous) => ExamWorkflowStatuses.Submitted,
            "Approve" when previous is ExamWorkflowStatuses.Submitted or ExamWorkflowStatuses.UnderReview
                => ExamWorkflowStatuses.Approved,
            "RequestChanges" when previous is ExamWorkflowStatuses.Submitted or ExamWorkflowStatuses.UnderReview
                => ExamWorkflowStatuses.ChangesRequested,
            "Lock" when previous is ExamWorkflowStatuses.Approved or ExamWorkflowStatuses.Published
                => ExamWorkflowStatuses.Locked,
            "Reopen" when previous is ExamWorkflowStatuses.Locked or ExamWorkflowStatuses.Approved or ExamWorkflowStatuses.Published
                => ExamWorkflowStatuses.ChangesRequested,
            "Archive" => ExamWorkflowStatuses.Archived,
            _ => null
        };

        if (next is null)
        {
            TempData["Error"] = $"Cannot {actionName} a paper in status {previous}.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        paper.Status = next;
        paper.ModifiedBy = User.Identity?.Name;
        paper.ModifiedAt = DateTime.UtcNow;
        if (next == ExamWorkflowStatuses.Approved)
        {
            paper.ApprovedBy = User.Identity?.Name;
            paper.ApprovedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        await _audit.LogAsync("ExamPaper", id, actionName, previous, next, User.Identity?.Name);
        TempData["Success"] = $"Paper status updated to {next}.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var paper = await _context.ExamPapers.FindAsync(id);
        if (paper is null)
        {
            return NotFound();
        }

        if (paper.Status is ExamWorkflowStatuses.Approved or ExamWorkflowStatuses.Published or ExamWorkflowStatuses.Locked)
        {
            TempData["Error"] = "Approved, published, or locked papers cannot be deleted. Archive instead.";
            return RedirectToAction(nameof(Index));
        }

        _context.ExamPapers.Remove(paper);
        await _context.SaveChangesAsync();
        await _audit.LogAsync("ExamPaper", id, "Deleted", paper.Status, "Deleted", User.Identity?.Name);
        TempData["Success"] = "Paper deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<ExamPaper?> LoadPaperAsync(int id) =>
        await _context.ExamPapers
            .AsNoTracking()
            .Include(p => p.Class)
            .Include(p => p.Subject)
            .Include(p => p.AssessmentType)
            .Include(p => p.Sections.OrderBy(s => s.DisplayOrder))
                .ThenInclude(s => s.Questions.OrderBy(q => q.DisplayOrder))
            .FirstOrDefaultAsync(p => p.Id == id);

    private async Task RecalculatePaperTotalAsync(int paperId)
    {
        var paper = await _context.ExamPapers
            .Include(p => p.Sections)
            .FirstOrDefaultAsync(p => p.Id == paperId);
        if (paper is null)
        {
            return;
        }

        paper.TotalMarks = paper.Sections.Sum(s => s.TotalMarks);
        await _context.SaveChangesAsync();
    }

    private static void NormalizePaper(ExamPaper model)
    {
        if (model.Language is not PaperLanguages.Mixed)
        {
            model.TextDirection = PaperLanguages.DefaultDirection(model.Language);
        }
    }

    private async Task ValidatePaperAsync(ExamPaper model, int? excludeId = null)
    {
        if (model.PassingMarks > model.TotalMarks && model.TotalMarks > 0)
        {
            ModelState.AddModelError(nameof(model.PassingMarks), "Passing marks cannot exceed total marks.");
        }

        var linked = await _context.ClassSubjects.AnyAsync(cs =>
            cs.ClassId == model.ClassId && cs.SubjectId == model.SubjectId);
        if (!linked)
        {
            ModelState.AddModelError(nameof(model.SubjectId), "Subject must be assigned to the selected class.");
        }

        if (!string.IsNullOrWhiteSpace(model.PaperCode))
        {
            var codeExists = await _context.ExamPapers.AnyAsync(p =>
                p.PaperCode == model.PaperCode && (!excludeId.HasValue || p.Id != excludeId.Value));
            if (codeExists)
            {
                ModelState.AddModelError(nameof(model.PaperCode), "Paper code already exists.");
            }
        }
    }

    private static ExamPaperQuestionFormViewModel BuildQuestionForm(ExamPaper paper, int? editQuestionId)
    {
        if (editQuestionId.HasValue)
        {
            var question = paper.Sections.SelectMany(s => s.Questions)
                .FirstOrDefault(q => q.Id == editQuestionId.Value);
            if (question is not null)
            {
                var options = ExamPaperQuestionOptionsSerializer.Deserialize(question.OptionsJson);
                int? correctIndex = null;
                if (!string.IsNullOrWhiteSpace(question.CorrectAnswer))
                {
                    for (var i = 0; i < options.Count; i++)
                    {
                        if (string.Equals(options[i].OptionKey, question.CorrectAnswer, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(options[i].OptionText, question.CorrectAnswer, StringComparison.OrdinalIgnoreCase))
                        {
                            correctIndex = i;
                            options[i].IsCorrect = true;
                            break;
                        }
                    }
                }

                return new ExamPaperQuestionFormViewModel
                {
                    PaperId = paper.Id,
                    SectionId = question.ExamPaperSectionId,
                    QuestionId = question.Id,
                    QuestionText = question.QuestionText,
                    QuestionType = question.QuestionType,
                    Marks = question.Marks,
                    Options = options,
                    CorrectOptionIndex = correctIndex,
                    OptionDisplayType = McqOptionDisplayTypes.Normalize(question.OptionDisplayType),
                    OptionAlignment = McqOptionAlignments.Normalize(question.OptionAlignment)
                };
            }
        }

        var firstSectionId = paper.Sections.OrderBy(s => s.DisplayOrder).FirstOrDefault()?.Id ?? 0;
        return new ExamPaperQuestionFormViewModel
        {
            PaperId = paper.Id,
            SectionId = firstSectionId,
            QuestionType = QuestionTypes.ShortAnswer,
            Marks = 1,
            OptionDisplayType = McqOptionDisplayTypes.Alphabetical,
            OptionAlignment = McqOptionAlignments.Vertical
        };
    }

    private async Task<IActionResult> EditWithQuestionFormAsync(int paperId, ExamPaperQuestionFormViewModel form)
    {
        var full = await _context.ExamPapers
            .Include(p => p.Sections.OrderBy(s => s.DisplayOrder))
                .ThenInclude(s => s.Questions.OrderBy(q => q.DisplayOrder))
            .FirstAsync(p => p.Id == paperId);
        await PopulateLookupsAsync(full);
        ViewBag.QuestionForm = form;
        return View(nameof(Edit), full);
    }

    private void ValidateQuestionForm(ExamPaperQuestionFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.QuestionText))
        {
            ModelState.AddModelError(nameof(model.QuestionText), "Question is required.");
        }

        if (model.Marks <= 0)
        {
            ModelState.AddModelError(nameof(model.Marks), "Marks must be greater than zero.");
        }

        if (!model.IsMultipleChoice)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(model.OptionDisplayType)
            || !McqOptionDisplayTypes.IsValid(model.OptionDisplayType))
        {
            ModelState.AddModelError(nameof(model.OptionDisplayType), "Option Display Type is required.");
        }

        if (string.IsNullOrWhiteSpace(model.OptionAlignment)
            || !McqOptionAlignments.IsValid(model.OptionAlignment))
        {
            ModelState.AddModelError(nameof(model.OptionAlignment), "Option Alignment is required.");
        }

        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        if (model.Options.Any(o => string.IsNullOrWhiteSpace(o.OptionText)))
        {
            ModelState.AddModelError(nameof(model.Options), "All four options are required for a multiple-choice question.");
        }

        if (!model.CorrectOptionIndex.HasValue
            || model.CorrectOptionIndex.Value < 0
            || model.CorrectOptionIndex.Value > 3)
        {
            ModelState.AddModelError(nameof(model.CorrectOptionIndex), "Please select the correct answer.");
        }

        var normalized = model.Options
            .Select(o => (o.OptionText ?? string.Empty).Trim().ToLowerInvariant())
            .Where(t => t.Length > 0)
            .ToList();
        if (normalized.Count != normalized.Distinct().Count())
        {
            ModelState.AddModelError(nameof(model.Options), "Options must not be duplicated.");
        }
    }

    private static void NormalizeMcqOptions(ExamPaperQuestionFormViewModel model)
    {
        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        for (var i = 0; i < model.Options.Count; i++)
        {
            model.Options[i].OptionText = (model.Options[i].OptionText ?? string.Empty).Trim();
            model.Options[i].IsCorrect = model.CorrectOptionIndex == i;
        }
    }

    private static void ApplyMcqFields(ExamPaperQuestion question, ExamPaperQuestionFormViewModel model)
    {
        if (model.IsMultipleChoice)
        {
            NormalizeMcqOptions(model);
            question.OptionsJson = ExamPaperQuestionOptionsSerializer.Serialize(model.Options);
            question.CorrectAnswer = model.CorrectOptionIndex.HasValue
                ? model.Options[model.CorrectOptionIndex.Value].OptionKey
                : null;
            question.OptionDisplayType = McqOptionDisplayTypes.Normalize(model.OptionDisplayType);
            question.OptionAlignment = McqOptionAlignments.Normalize(model.OptionAlignment);
        }
        else
        {
            question.OptionsJson = null;
            question.CorrectAnswer = null;
            question.OptionDisplayType = null;
            question.OptionAlignment = null;
        }
    }

    private async Task PopulateLookupsAsync(ExamPaper model)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(), "Id", "Name", model.ClassId);

        var subjects = model.ClassId > 0
            ? await _context.ClassSubjects.Where(cs => cs.ClassId == model.ClassId)
                .Select(cs => cs.Subject!).OrderBy(s => s.Name).ToListAsync()
            : await _context.Subjects.OrderBy(s => s.Name).ToListAsync();

        ViewBag.Subjects = new SelectList(subjects, "Id", "Name", model.SubjectId);
        ViewBag.AssessmentTypes = new SelectList(
            await _context.AssessmentTypes.Where(t => t.Status == RecordStatus.Active)
                .OrderBy(t => t.DisplayOrder).ToListAsync(),
            "Id", "Name", model.AssessmentTypeId);
        ViewBag.Languages = new SelectList(PaperLanguages.All, model.Language);
        ViewBag.QuestionTypes = new SelectList(QuestionTypes.All);
        ViewBag.OptionDisplayTypes = new SelectList(
            McqOptionDisplayTypes.Choices.Select(c => new { c.Value, c.Text }),
            "Value",
            "Text");
        ViewBag.OptionAlignments = new SelectList(
            McqOptionAlignments.Choices.Select(c => new { c.Value, c.Text }),
            "Value",
            "Text");
    }
}
