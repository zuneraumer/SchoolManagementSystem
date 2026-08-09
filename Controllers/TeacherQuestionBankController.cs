using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services;
using SchoolManagment.Services.Exam;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Teacher")]
public class TeacherQuestionBankController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ITeacherContextService _teacherContext;
    private readonly ITeacherAuditService _audit;
    private readonly IExamAuditService _examAudit;

    public TeacherQuestionBankController(
        ApplicationDbContext db,
        ITeacherContextService teacherContext,
        ITeacherAuditService audit,
        IExamAuditService examAudit)
    {
        _db = db;
        _teacherContext = teacherContext;
        _audit = audit;
        _examAudit = examAudit;
    }

    [HttpGet]
    public async Task<IActionResult> Index(TeacherQuestionBankFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        await FillFilterAsync(teacher.Id, filter);

        var query = _db.QuestionBankItems.AsNoTracking()
            .Include(i => i.Class)
            .Include(i => i.Subject)
            .Where(i => i.CreatedBy == actor
                        && i.ClassId.HasValue
                        && i.SubjectId.HasValue
                        && _db.TeacherClassSubjects.Any(a =>
                            a.TeacherId == teacher.Id
                            && a.Status == RecordStatus.Active
                            && a.ClassId == i.ClassId
                            && a.SubjectId == i.SubjectId));

        if (filter.ClassId.HasValue) query = query.Where(i => i.ClassId == filter.ClassId);
        if (filter.SubjectId.HasValue) query = query.Where(i => i.SubjectId == filter.SubjectId);
        if (!string.IsNullOrWhiteSpace(filter.Chapter))
            query = query.Where(i => i.Chapter != null && i.Chapter.Contains(filter.Chapter));
        if (!string.IsNullOrWhiteSpace(filter.Topic))
            query = query.Where(i => i.Topic != null && i.Topic.Contains(filter.Topic));
        if (!string.IsNullOrWhiteSpace(filter.QuestionType))
            query = query.Where(i => i.QuestionType == filter.QuestionType);
        if (!string.IsNullOrWhiteSpace(filter.Language))
            query = query.Where(i => i.Language == filter.Language);
        if (!string.IsNullOrWhiteSpace(filter.Difficulty))
            query = query.Where(i => i.Difficulty == filter.Difficulty);
        if (filter.Marks.HasValue)
            query = query.Where(i => i.Marks == filter.Marks.Value);
        if (string.Equals(filter.Status, "Archived", StringComparison.OrdinalIgnoreCase))
            query = query.Where(i => i.IsArchived);
        else if (string.Equals(filter.Status, "Active", StringComparison.OrdinalIgnoreCase)
                 || string.IsNullOrWhiteSpace(filter.Status))
            query = query.Where(i => !i.IsArchived);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            query = query.Where(i => i.QuestionText.Contains(s)
                || (i.Chapter != null && i.Chapter.Contains(s))
                || (i.Topic != null && i.Topic.Contains(s)));
        }

        filter.Page = filter.Page < 1 ? 1 : filter.Page;
        filter.PageSize = filter.PageSize is < 5 or > 100 ? 20 : filter.PageSize;
        filter.TotalCount = await query.CountAsync();

        query = (filter.SortBy, filter.SortDesc) switch
        {
            ("Marks", true) => query.OrderByDescending(i => i.Marks),
            ("Marks", false) => query.OrderBy(i => i.Marks),
            ("Type", true) => query.OrderByDescending(i => i.QuestionType),
            ("Type", false) => query.OrderBy(i => i.QuestionType),
            ("Subject", true) => query.OrderByDescending(i => i.Subject!.Name),
            ("Subject", false) => query.OrderBy(i => i.Subject!.Name),
            (_, false) => query.OrderBy(i => i.CreatedAt),
            _ => query.OrderByDescending(i => i.CreatedAt)
        };

        var items = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        ViewBag.Items = items;
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var model = new TeacherQuestionBankFormViewModel
        {
            AcademicYear = TeacherPortalDefaults.CurrentAcademicYear(),
            Language = PaperLanguages.English,
            TextDirection = "ltr",
            QuestionType = QuestionTypes.ShortAnswer,
            Marks = 1,
            Difficulty = "Medium"
        };
        await FillFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TeacherQuestionBankFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        Normalize(model);
        ValidateQuestion(model);
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, model.ClassId, model.SubjectId))
            ModelState.AddModelError(string.Empty, "You are not authorized to access this class/subject.");

        if (!ModelState.IsValid)
        {
            await FillFormAsync(teacher.Id, model);
            return View(model);
        }

        var actor = ActorName(teacher);
        var entity = MapToEntity(model, actor);
        ApplyOptions(entity, model);
        _db.QuestionBankItems.Add(entity);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "QuestionCreated", nameof(QuestionBankItem), entity.Id, entity.QuestionText, actor);
        await _examAudit.LogAsync("QuestionBankItem", entity.Id, "Created", null, "Active", actor);
        TempData["Success"] = "Question added to bank.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var entity = await LoadOwnedAsync(id, actor);
        if (entity is null) return NotFound();
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, entity.ClassId ?? 0, entity.SubjectId ?? 0))
            return Forbid();

        var model = MapToForm(entity);
        await FillFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TeacherQuestionBankFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (id != model.Id) return BadRequest();
        var actor = ActorName(teacher);
        var entity = await LoadOwnedAsync(id, actor, tracking: true);
        if (entity is null) return NotFound();

        Normalize(model);
        ValidateQuestion(model);
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, model.ClassId, model.SubjectId))
            ModelState.AddModelError(string.Empty, "You are not authorized to access this class/subject.");

        if (!ModelState.IsValid)
        {
            await FillFormAsync(teacher.Id, model);
            return View(model);
        }

        ApplyForm(entity, model, actor);
        await SyncOptionsAsync(entity, model);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "QuestionEdited", nameof(QuestionBankItem), entity.Id, entity.QuestionText, actor);
        TempData["Success"] = "Question updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var entity = await LoadOwnedAsync(id, actor);
        if (entity is null) return NotFound();
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, entity.ClassId ?? 0, entity.SubjectId ?? 0))
            return Forbid();
        return View(entity);
    }

    [HttpGet]
    public async Task<IActionResult> Preview(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var entity = await LoadOwnedAsync(id, actor);
        if (entity is null) return NotFound();
        ViewBag.ShowAnswers = true;
        return View("Details", entity);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicate(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var src = await LoadOwnedAsync(id, actor);
        if (src is null) return NotFound();

        var copy = new QuestionBankItem
        {
            ClassId = src.ClassId,
            SubjectId = src.SubjectId,
            QuestionType = src.QuestionType,
            QuestionText = src.QuestionText + " (Copy)",
            Language = src.Language,
            TextDirection = src.TextDirection,
            Marks = src.Marks,
            Difficulty = src.Difficulty,
            Chapter = src.Chapter,
            Topic = src.Topic,
            CorrectAnswer = src.CorrectAnswer,
            ModelAnswer = src.ModelAnswer,
            Explanation = src.Explanation,
            TeacherNotes = src.TeacherNotes,
            IsMandatory = src.IsMandatory,
            CreatedBy = actor,
            CreatedAt = DateTime.UtcNow
        };
        foreach (var opt in src.Options.OrderBy(o => o.DisplayOrder))
        {
            copy.Options.Add(new QuestionOption
            {
                OptionKey = opt.OptionKey,
                OptionText = opt.OptionText,
                IsCorrect = opt.IsCorrect,
                DisplayOrder = opt.DisplayOrder
            });
        }

        _db.QuestionBankItems.Add(copy);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "QuestionDuplicated", nameof(QuestionBankItem), copy.Id, copy.QuestionText, actor);
        TempData["Success"] = "Question duplicated.";
        return RedirectToAction(nameof(Edit), new { id = copy.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var entity = await LoadOwnedAsync(id, actor, tracking: true);
        if (entity is null) return NotFound();
        entity.IsArchived = true;
        entity.ModifiedBy = actor;
        entity.ModifiedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "QuestionArchived", nameof(QuestionBankItem), id, null, actor);
        TempData["Success"] = "Question archived.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var entity = await LoadOwnedAsync(id, actor, tracking: true, includeArchived: true);
        if (entity is null) return NotFound();
        entity.IsArchived = false;
        entity.ModifiedBy = actor;
        entity.ModifiedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Question restored.";
        return RedirectToAction(nameof(Index), new { Status = "Active" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        return await Archive(id);
    }

    [HttpGet]
    public async Task<IActionResult> AddToExamPaper(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var question = await LoadOwnedAsync(id, actor);
        if (question is null) return NotFound();

        var papers = await _db.ExamPapers.AsNoTracking()
            .Where(p => p.CreatedBy == actor
                        && ExamWorkflowStatuses.IsEditable(p.Status)
                        && p.ClassId == question.ClassId
                        && p.SubjectId == question.SubjectId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new { p.Id, Title = p.PaperTitle + " (" + p.PaperCode + ")" })
            .ToListAsync();

        ViewBag.QuestionId = id;
        ViewBag.QuestionPreview = question.QuestionText.Length > 120
            ? question.QuestionText[..120] + "…"
            : question.QuestionText;
        ViewBag.Papers = new SelectList(papers, "Id", "Title");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToExamPaper(int questionId, int paperId, int? sectionId)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        var question = await LoadOwnedAsync(questionId, actor);
        if (question is null) return NotFound();

        var paper = await _db.ExamPapers
            .Include(p => p.Sections).ThenInclude(s => s.Questions)
            .FirstOrDefaultAsync(p => p.Id == paperId && p.CreatedBy == actor);
        if (paper is null) return NotFound();
        if (!ExamWorkflowStatuses.IsEditable(paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(AddToExamPaper), new { id = questionId });
        }
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, paper.ClassId, paper.SubjectId))
            return Forbid();

        var section = sectionId.HasValue
            ? paper.Sections.FirstOrDefault(s => s.Id == sectionId.Value)
            : paper.Sections.OrderBy(s => s.DisplayOrder).FirstOrDefault();
        if (section is null)
        {
            section = new ExamPaperSection
            {
                Title = "Section A",
                Language = paper.Language,
                TextDirection = paper.TextDirection,
                DisplayOrder = 1
            };
            paper.Sections.Add(section);
            await _db.SaveChangesAsync();
        }

        var number = section.Questions.Count == 0 ? 1 : section.Questions.Max(q => q.QuestionNumber) + 1;
        var paperQuestion = new ExamPaperQuestion
        {
            QuestionBankItemId = question.Id,
            QuestionNumber = number,
            QuestionType = question.QuestionType,
            QuestionText = question.QuestionText,
            Language = question.Language,
            TextDirection = question.TextDirection,
            Marks = question.Marks,
            ModelAnswer = question.ModelAnswer,
            TeacherNotes = question.TeacherNotes,
            CorrectAnswer = question.CorrectAnswer,
            IsMandatory = question.IsMandatory,
            DisplayOrder = number
        };

        if (string.Equals(question.QuestionType, QuestionTypes.MultipleChoice, StringComparison.OrdinalIgnoreCase))
        {
            var opts = question.Options.OrderBy(o => o.DisplayOrder)
                .Select(o => new ExamPaperQuestionOptionViewModel
                {
                    OptionKey = o.OptionKey,
                    OptionText = o.OptionText,
                    IsCorrect = o.IsCorrect,
                    DisplayOrder = o.DisplayOrder
                }).ToList();
            ExamPaperQuestionOptionsSerializer.EnsureFourOptions(opts);
            paperQuestion.OptionsJson = ExamPaperQuestionOptionsSerializer.Serialize(opts);
            paperQuestion.CorrectAnswer = opts.FirstOrDefault(o => o.IsCorrect)?.OptionKey ?? question.CorrectAnswer;
            paperQuestion.OptionDisplayType = McqOptionDisplayTypes.Alphabetical;
            paperQuestion.OptionAlignment = McqOptionAlignments.Vertical;
        }

        section.Questions.Add(paperQuestion);
        await _db.SaveChangesAsync();
        section.TotalMarks = section.Questions.Sum(q => q.Marks);
        paper.TotalMarks = paper.Sections.Sum(s => s.TotalMarks);
        paper.ModifiedAt = DateTime.UtcNow;
        paper.ModifiedBy = actor;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Question added to exam paper.";
        return RedirectToAction("Edit", "TeacherExamPapers", new { id = paper.Id });
    }

    private string ActorName(Teacher teacher) =>
        teacher.UserName ?? User.Identity?.Name ?? string.Empty;

    private async Task<Teacher?> RequireTeacherAsync()
    {
        var teacher = await _teacherContext.GetCurrentTeacherAsync(User);
        if (teacher is null) return null;
        // Ensure UserName available for CreatedBy scoping
        if (string.IsNullOrWhiteSpace(teacher.UserName))
        {
            teacher = await _db.Teachers.AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == teacher.Id);
        }
        return teacher;
    }

    private async Task<QuestionBankItem?> LoadOwnedAsync(int id, string? userName, bool tracking = false, bool includeArchived = true)
    {
        IQueryable<QuestionBankItem> q = tracking ? _db.QuestionBankItems : _db.QuestionBankItems.AsNoTracking();
        q = q.Include(i => i.Options).Include(i => i.Class).Include(i => i.Subject)
            .Where(i => i.Id == id && i.CreatedBy == userName);
        if (!includeArchived) q = q.Where(i => !i.IsArchived);
        return await q.FirstOrDefaultAsync();
    }

    private void Normalize(TeacherQuestionBankFormViewModel model)
    {
        if (model.Language is not PaperLanguages.Mixed)
            model.TextDirection = PaperLanguages.DefaultDirection(model.Language);
        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        for (var i = 0; i < model.Options.Count; i++)
        {
            model.Options[i].OptionKey = ((char)('A' + i)).ToString();
            model.Options[i].DisplayOrder = i + 1;
            model.Options[i].OptionText = (model.Options[i].OptionText ?? string.Empty).Trim();
            model.Options[i].IsCorrect = model.CorrectOptionIndex == i;
        }
    }

    private void ValidateQuestion(TeacherQuestionBankFormViewModel model)
    {
        if (model.Marks <= 0)
            ModelState.AddModelError(nameof(model.Marks), "Marks must be greater than zero.");

        if (!model.IsMultipleChoice) return;

        if (model.Options.Any(o => string.IsNullOrWhiteSpace(o.OptionText)))
            ModelState.AddModelError(nameof(model.Options), "All four options are required for a multiple-choice question.");

        if (!model.CorrectOptionIndex.HasValue || model.CorrectOptionIndex is < 0 or > 3)
            ModelState.AddModelError(nameof(model.CorrectOptionIndex), "Please select the correct answer.");

        var texts = model.Options.Select(o => o.OptionText.Trim().ToLowerInvariant()).Where(t => t.Length > 0).ToList();
        if (texts.Count != texts.Distinct().Count())
            ModelState.AddModelError(nameof(model.Options), "Options must not be duplicated.");

        if (!McqOptionDisplayTypes.IsValid(model.OptionDisplayType))
            ModelState.AddModelError(nameof(model.OptionDisplayType), "Option Display Type is required.");
    }

    private static QuestionBankItem MapToEntity(TeacherQuestionBankFormViewModel model, string? userName)
    {
        var notes = BuildNotes(model);
        return new QuestionBankItem
        {
            ClassId = model.ClassId,
            SubjectId = model.SubjectId,
            QuestionType = model.QuestionType,
            QuestionText = model.QuestionText.Trim(),
            Language = model.Language,
            TextDirection = model.TextDirection,
            Marks = model.Marks,
            Difficulty = model.Difficulty,
            Chapter = string.IsNullOrWhiteSpace(model.Chapter) ? null : model.Chapter.Trim(),
            Topic = string.IsNullOrWhiteSpace(model.Topic) ? null : model.Topic.Trim(),
            CorrectAnswer = model.IsMultipleChoice
                ? model.Options.ElementAtOrDefault(model.CorrectOptionIndex ?? -1)?.OptionKey
                : model.CorrectAnswer,
            ModelAnswer = model.ModelAnswer,
            Explanation = model.Explanation,
            TeacherNotes = notes,
            IsMandatory = true,
            CreatedBy = userName,
            CreatedAt = DateTime.UtcNow
        };
    }

    private static void ApplyForm(QuestionBankItem entity, TeacherQuestionBankFormViewModel model, string? userName)
    {
        entity.ClassId = model.ClassId;
        entity.SubjectId = model.SubjectId;
        entity.QuestionType = model.QuestionType;
        entity.QuestionText = model.QuestionText.Trim();
        entity.Language = model.Language;
        entity.TextDirection = model.TextDirection;
        entity.Marks = model.Marks;
        entity.Difficulty = model.Difficulty;
        entity.Chapter = string.IsNullOrWhiteSpace(model.Chapter) ? null : model.Chapter.Trim();
        entity.Topic = string.IsNullOrWhiteSpace(model.Topic) ? null : model.Topic.Trim();
        entity.CorrectAnswer = model.IsMultipleChoice
            ? model.Options.ElementAtOrDefault(model.CorrectOptionIndex ?? -1)?.OptionKey
            : model.CorrectAnswer;
        entity.ModelAnswer = model.ModelAnswer;
        entity.Explanation = model.Explanation;
        entity.TeacherNotes = BuildNotes(model);
        entity.ModifiedBy = userName;
        entity.ModifiedAt = DateTime.UtcNow;
    }

    private static string? BuildNotes(TeacherQuestionBankFormViewModel model)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(model.LearningOutcome))
            parts.Add("Learning Outcome: " + model.LearningOutcome.Trim());
        if (!string.IsNullOrWhiteSpace(model.Instructions))
            parts.Add("Instructions: " + model.Instructions.Trim());
        if (!string.IsNullOrWhiteSpace(model.TeacherNotes))
            parts.Add(model.TeacherNotes.Trim());
        if (model.IsMultipleChoice && !string.IsNullOrWhiteSpace(model.OptionDisplayType))
            parts.Add("OptionDisplayType: " + McqOptionDisplayTypes.Normalize(model.OptionDisplayType));
        return parts.Count == 0 ? null : string.Join("\n", parts);
    }

    private static void ApplyOptions(QuestionBankItem entity, TeacherQuestionBankFormViewModel model)
    {
        entity.Options.Clear();
        if (!model.IsMultipleChoice) return;
        foreach (var opt in model.Options)
        {
            entity.Options.Add(new QuestionOption
            {
                OptionKey = opt.OptionKey,
                OptionText = opt.OptionText,
                IsCorrect = opt.IsCorrect,
                DisplayOrder = opt.DisplayOrder
            });
        }
    }

    private async Task SyncOptionsAsync(QuestionBankItem entity, TeacherQuestionBankFormViewModel model)
    {
        var existing = await _db.QuestionOptions.Where(o => o.QuestionBankItemId == entity.Id).ToListAsync();
        _db.QuestionOptions.RemoveRange(existing);
        if (!model.IsMultipleChoice) return;
        foreach (var opt in model.Options)
        {
            _db.QuestionOptions.Add(new QuestionOption
            {
                QuestionBankItemId = entity.Id,
                OptionKey = opt.OptionKey,
                OptionText = opt.OptionText,
                IsCorrect = opt.IsCorrect,
                DisplayOrder = opt.DisplayOrder
            });
        }
    }

    private static TeacherQuestionBankFormViewModel MapToForm(QuestionBankItem e)
    {
        var opts = e.Options.OrderBy(o => o.DisplayOrder).Select(o => new ExamPaperQuestionOptionViewModel
        {
            OptionKey = o.OptionKey,
            OptionText = o.OptionText,
            IsCorrect = o.IsCorrect,
            DisplayOrder = o.DisplayOrder
        }).ToList();
        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(opts);
        int? correct = null;
        for (var i = 0; i < opts.Count; i++)
        {
            if (opts[i].IsCorrect || string.Equals(opts[i].OptionKey, e.CorrectAnswer, StringComparison.OrdinalIgnoreCase))
            {
                correct = i;
                break;
            }
        }

        var displayType = McqOptionDisplayTypes.Alphabetical;
        if (!string.IsNullOrWhiteSpace(e.TeacherNotes))
        {
            var line = e.TeacherNotes.Split('\n')
                .FirstOrDefault(l => l.StartsWith("OptionDisplayType:", StringComparison.OrdinalIgnoreCase));
            if (line is not null)
                displayType = McqOptionDisplayTypes.Normalize(line.Split(':', 2).Last().Trim());
        }

        return new TeacherQuestionBankFormViewModel
        {
            Id = e.Id,
            AcademicYear = TeacherPortalDefaults.CurrentAcademicYear(),
            ClassId = e.ClassId ?? 0,
            SubjectId = e.SubjectId ?? 0,
            Section = e.Class?.Section,
            Chapter = e.Chapter,
            Topic = e.Topic,
            QuestionType = e.QuestionType,
            QuestionText = e.QuestionText,
            Language = e.Language,
            TextDirection = e.TextDirection,
            Marks = e.Marks,
            Difficulty = e.Difficulty,
            CorrectAnswer = e.CorrectAnswer,
            ModelAnswer = e.ModelAnswer,
            Explanation = e.Explanation,
            TeacherNotes = e.TeacherNotes,
            Options = opts,
            CorrectOptionIndex = correct,
            OptionDisplayType = displayType
        };
    }

    private async Task FillFilterAsync(int teacherId, TeacherQuestionBankFilterViewModel filter)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        filter.AcademicYears = assignments.Select(a => a.AcademicYear).Distinct().OrderByDescending(y => y)
            .Select(y => new SelectListItem(y, y, y == filter.AcademicYear)).ToList();
        if (filter.AcademicYears.Count == 0)
        {
            var y = TeacherPortalDefaults.CurrentAcademicYear();
            filter.AcademicYears.Add(new SelectListItem(y, y, true));
        }

        filter.Classes = assignments.GroupBy(a => a.ClassId).Select(g => g.First())
            .Select(a => new SelectListItem(TeacherAuthorization.FormatClass(a.Class), a.ClassId.ToString(), a.ClassId == filter.ClassId)).ToList();
        filter.Subjects = assignments.GroupBy(a => a.SubjectId).Select(g => g.First())
            .Select(a => new SelectListItem(a.Subject!.Name, a.SubjectId.ToString(), a.SubjectId == filter.SubjectId)).ToList();
        filter.QuestionTypes = QuestionTypes.All.Select(t => new SelectListItem(QuestionTypes.DisplayName(t), t, t == filter.QuestionType)).ToList();
        filter.Languages = PaperLanguages.All.Select(l => new SelectListItem(l, l, l == filter.Language)).ToList();
        filter.Difficulties = new[] { "Easy", "Medium", "Hard" }.Select(d => new SelectListItem(d, d, d == filter.Difficulty)).ToList();
        filter.Statuses = new[] { "Active", "Archived" }.Select(s => new SelectListItem(s, s, s == filter.Status)).ToList();
    }

    private async Task FillFormAsync(int teacherId, TeacherQuestionBankFormViewModel model)
    {
        var filter = new TeacherQuestionBankFilterViewModel();
        await FillFilterAsync(teacherId, filter);
        model.AcademicYears = filter.AcademicYears;
        model.Classes = filter.Classes;
        model.Subjects = filter.Subjects;
        model.QuestionTypeOptions = QuestionTypes.All.Select(t => new SelectListItem(QuestionTypes.DisplayName(t), t, t == model.QuestionType)).ToList();
        model.Languages = PaperLanguages.All.Select(l => new SelectListItem(l, l, l == model.Language)).ToList();
        model.Difficulties = new[] { "Easy", "Medium", "Hard" }.Select(d => new SelectListItem(d, d, d == model.Difficulty)).ToList();
        model.OptionDisplayTypes = McqOptionDisplayTypes.Choices
            .Select(c => new SelectListItem(c.Text, c.Value, c.Value == model.OptionDisplayType)).ToList();
        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
    }
}
