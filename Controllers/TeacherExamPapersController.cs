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
public class TeacherExamPapersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITeacherContextService _teacherContext;
    private readonly IExamAuditService _audit;
    private readonly ITeacherAuditService _teacherAudit;

    public TeacherExamPapersController(
        ApplicationDbContext context,
        ITeacherContextService teacherContext,
        IExamAuditService audit,
        ITeacherAuditService teacherAudit)
    {
        _context = context;
        _teacherContext = teacherContext;
        _audit = audit;
        _teacherAudit = teacherAudit;
    }

    [HttpGet]
    public async Task<IActionResult> Index(TeacherExamPaperFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        await FillFilterAsync(teacher.Id, filter);

        var query = ScopedPapersQuery(teacher.Id, actor);

        if (!string.IsNullOrWhiteSpace(filter.AcademicYear))
            query = query.Where(p => p.AcademicYear == filter.AcademicYear);
        if (!string.IsNullOrWhiteSpace(filter.Term))
            query = query.Where(p => p.Term == filter.Term);
        if (!string.IsNullOrWhiteSpace(filter.Examination))
            query = query.Where(p => p.ExaminationName.Contains(filter.Examination));
        if (filter.ClassId.HasValue)
            query = query.Where(p => p.ClassId == filter.ClassId.Value);
        if (filter.SubjectId.HasValue)
            query = query.Where(p => p.SubjectId == filter.SubjectId.Value);
        if (!string.IsNullOrWhiteSpace(filter.Language))
            query = query.Where(p => p.Language == filter.Language);
        if (!string.IsNullOrWhiteSpace(filter.Status))
            query = query.Where(p => p.Status == filter.Status);
        if (filter.DateFrom.HasValue)
            query = query.Where(p => p.ExaminationDate >= filter.DateFrom.Value);
        if (filter.DateTo.HasValue)
            query = query.Where(p => p.ExaminationDate <= filter.DateTo.Value);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            query = query.Where(p => p.PaperTitle.Contains(s)
                || (p.PaperCode != null && p.PaperCode.Contains(s))
                || (p.ExaminationName != null && p.ExaminationName.Contains(s)));
        }

        filter.Page = filter.Page < 1 ? 1 : filter.Page;
        filter.PageSize = filter.PageSize is < 5 or > 100 ? 20 : filter.PageSize;
        filter.TotalCount = await query.CountAsync();

        var items = await query
            .Include(p => p.Class)
            .Include(p => p.Subject)
            .OrderByDescending(p => p.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .AsNoTracking()
            .ToListAsync();

        ViewBag.Items = items;
        ViewBag.Actor = actor;
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        var model = new ExamPaper
        {
            SchoolName = "School Management System",
            AcademicYear = TeacherPortalDefaults.CurrentAcademicYear(),
            Language = PaperLanguages.English,
            TextDirection = "ltr",
            Status = ExamWorkflowStatuses.Draft,
            ExaminationDate = DateTime.Today,
            TotalMarks = 100,
            PassingMarks = 40,
            TeacherName = teacher.FullName
        };
        await PopulateLookupsAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ExamPaper model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        NormalizePaper(model);
        await ValidatePaperAsync(teacher.Id, model);
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(teacher.Id, model);
            return View(model);
        }

        model.TeacherName = teacher.FullName;
        model.CreatedBy = actor;
        model.CreatedAt = DateTime.UtcNow;
        model.Status = ExamWorkflowStatuses.Draft;
        _context.ExamPapers.Add(model);
        await _context.SaveChangesAsync();

        await _audit.LogAsync("ExamPaper", model.Id, "Created", null, model.Status, actor);
        await _teacherAudit.LogAsync(teacher.Id, "ExamPaperCreated", nameof(ExamPaper), model.Id, model.PaperTitle, actor);
        TempData["Success"] = "Examination paper created as draft.";
        return RedirectToAction(nameof(Edit), new { id = model.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, int? editQuestionId = null)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await _context.ExamPapers
            .Include(p => p.Sections.OrderBy(s => s.DisplayOrder))
                .ThenInclude(s => s.Questions.OrderBy(q => q.DisplayOrder))
            .FirstOrDefaultAsync(p => p.Id == id);
        if (paper is null) return NotFound();

        if (!IsOwned(paper, actor))
        {
            if (await CanViewAsync(teacher.Id, paper, actor))
                return RedirectToAction(nameof(Preview), new { id });
            return Forbid();
        }

        if (!TeacherCanEditStatus(paper.Status))
        {
            TempData["Info"] = $"Paper is {paper.Status}. You can preview or print, but not edit content.";
        }

        await PopulateLookupsAsync(teacher.Id, paper);
        ViewBag.QuestionForm = BuildQuestionForm(paper, editQuestionId);
        ViewBag.CanEdit = TeacherCanEditStatus(paper.Status);
        return View(paper);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ExamPaper model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);
        if (id != model.Id) return BadRequest();

        var existing = await _context.ExamPapers.FindAsync(id);
        if (existing is null) return NotFound();
        if (!IsOwned(existing, actor)) return Forbid();
        if (!TeacherCanEditStatus(existing.Status))
        {
            TempData["Error"] = $"Paper is {existing.Status} and cannot be edited.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        NormalizePaper(model);
        await ValidatePaperAsync(teacher.Id, model, id);
        if (!ModelState.IsValid)
        {
            model.Sections = existing.Sections;
            await PopulateLookupsAsync(teacher.Id, model);
            ViewBag.CanEdit = true;
            ViewBag.QuestionForm = BuildQuestionForm(existing, null);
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
        existing.TeacherName = teacher.FullName;
        existing.GeneralInstructions = model.GeneralInstructions;
        existing.ModifiedBy = actor;
        existing.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _audit.LogAsync("ExamPaper", id, "Edited", existing.Status, existing.Status, actor);
        await _teacherAudit.LogAsync(teacher.Id, "ExamPaperEdited", nameof(ExamPaper), id, existing.PaperTitle, actor);
        TempData["Success"] = "Paper updated.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSection(int id, string title, string? instructions)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await _context.ExamPapers
            .Include(p => p.Sections)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (paper is null) return NotFound();
        if (!IsOwned(paper, actor)) return Forbid();
        if (!TeacherCanEditStatus(paper.Status))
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
        paper.ModifiedBy = actor;
        await _context.SaveChangesAsync();
        TempData["Success"] = "Section added.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSection(int id, int sectionId, string title, string? instructions)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await _context.ExamPapers.FindAsync(id);
        if (paper is null) return NotFound();
        if (!IsOwned(paper, actor)) return Forbid();
        if (!TeacherCanEditStatus(paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var section = await _context.ExamPaperSections
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.ExamPaperId == id);
        if (section is null) return NotFound();

        if (string.IsNullOrWhiteSpace(title))
        {
            TempData["Error"] = "Section title is required.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        section.Title = title.Trim();
        section.Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim();
        paper.ModifiedAt = DateTime.UtcNow;
        paper.ModifiedBy = actor;
        await _context.SaveChangesAsync();
        TempData["Success"] = "Section updated.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddQuestion(ExamPaperQuestionFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        NormalizeMcqOptions(model);

        var paper = await _context.ExamPapers.FindAsync(model.PaperId);
        if (paper is null) return NotFound();
        if (!IsOwned(paper, actor)) return Forbid();
        if (!TeacherCanEditStatus(paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id = model.PaperId });
        }

        var section = await _context.ExamPaperSections
            .Include(s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == model.SectionId && s.ExamPaperId == model.PaperId);
        if (section is null) return NotFound();

        ValidateQuestionForm(model);
        if (!ModelState.IsValid)
            return await EditWithQuestionFormAsync(teacher.Id, model.PaperId, model);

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
        paper.ModifiedBy = actor;
        await _context.SaveChangesAsync();
        await RecalculatePaperTotalAsync(model.PaperId);
        TempData["Success"] = "Question added.";
        return RedirectToAction(nameof(Edit), new { id = model.PaperId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditQuestion(ExamPaperQuestionFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        NormalizeMcqOptions(model);

        if (!model.QuestionId.HasValue) return BadRequest();

        var question = await _context.ExamPaperQuestions
            .Include(q => q.Section)!.ThenInclude(s => s!.Paper)
            .Include(q => q.Section)!.ThenInclude(s => s!.Questions)
            .FirstOrDefaultAsync(q => q.Id == model.QuestionId.Value);
        if (question?.Section?.Paper is null || question.Section.ExamPaperId != model.PaperId)
            return NotFound();
        if (!IsOwned(question.Section.Paper, actor)) return Forbid();
        if (!TeacherCanEditStatus(question.Section.Paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id = model.PaperId });
        }

        ValidateQuestionForm(model);
        if (!ModelState.IsValid)
            return await EditWithQuestionFormAsync(teacher.Id, model.PaperId, model);

        question.QuestionText = model.QuestionText.Trim();
        question.QuestionType = model.QuestionType;
        question.Marks = model.Marks;
        ApplyMcqFields(question, model);

        question.Section.TotalMarks = question.Section.Questions.Sum(q => q.Marks);
        question.Section.Paper.ModifiedAt = DateTime.UtcNow;
        question.Section.Paper.ModifiedBy = actor;
        await _context.SaveChangesAsync();
        await RecalculatePaperTotalAsync(model.PaperId);
        TempData["Success"] = "Question updated.";
        return RedirectToAction(nameof(Edit), new { id = model.PaperId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQuestion(int id, int questionId)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var question = await _context.ExamPaperQuestions
            .Include(q => q.Section)!.ThenInclude(s => s!.Paper)
            .FirstOrDefaultAsync(q => q.Id == questionId);
        if (question?.Section?.Paper is null || question.Section.ExamPaperId != id)
            return NotFound();
        if (!IsOwned(question.Section.Paper, actor)) return Forbid();
        if (!TeacherCanEditStatus(question.Section.Paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var sectionId = question.ExamPaperSectionId;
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

    [HttpGet]
    public async Task<IActionResult> Preview(int id, bool answerKey = false)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await LoadPaperAsync(id);
        if (paper is null) return NotFound();
        if (!await CanViewAsync(teacher.Id, paper, actor)) return Forbid();

        ViewBag.AnswerKey = answerKey;
        return View(paper);
    }

    [HttpGet]
    public async Task<IActionResult> Print(int id, bool answerKey = false)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await LoadPaperAsync(id);
        if (paper is null) return NotFound();
        if (!await CanViewAsync(teacher.Id, paper, actor)) return Forbid();

        ViewBag.AnswerKey = answerKey;
        return View(paper);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicate(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var source = await LoadPaperAsync(id);
        if (source is null) return NotFound();
        if (!await CanViewAsync(teacher.Id, source, actor)) return Forbid();
        if (!await TeacherAuthorization.IsAssignedAsync(_context, teacher.Id, source.ClassId, source.SubjectId))
            return Forbid();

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
            TeacherName = teacher.FullName,
            GeneralInstructions = source.GeneralInstructions,
            Status = ExamWorkflowStatuses.Draft,
            CreatedBy = actor,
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
        await _audit.LogAsync("ExamPaper", copy.Id, "Duplicated", null, copy.Status, actor,
            $"Duplicated from paper #{id}");
        await _teacherAudit.LogAsync(teacher.Id, "ExamPaperDuplicated", nameof(ExamPaper), copy.Id, copy.PaperTitle, actor);
        TempData["Success"] = "Paper duplicated as draft.";
        return RedirectToAction(nameof(Edit), new { id = copy.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, string actionName)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await _context.ExamPapers.FindAsync(id);
        if (paper is null) return NotFound();
        if (!IsOwned(paper, actor)) return Forbid();

        var previous = paper.Status;
        var next = actionName switch
        {
            "Submit" when ExamWorkflowStatuses.IsEditable(previous) => ExamWorkflowStatuses.Submitted,
            "Archive" => ExamWorkflowStatuses.Archived,
            _ => null
        };

        if (next is null)
        {
            TempData["Error"] = $"Teachers can only Submit or Archive. Cannot {actionName} a paper in status {previous}.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        paper.Status = next;
        paper.ModifiedBy = actor;
        paper.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        await _audit.LogAsync("ExamPaper", id, actionName, previous, next, actor);
        await _teacherAudit.LogAsync(teacher.Id, "ExamPaper" + actionName, nameof(ExamPaper), id, next, actor);
        TempData["Success"] = $"Paper status updated to {next}.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await _context.ExamPapers.FindAsync(id);
        if (paper is null) return NotFound();
        if (!IsOwned(paper, actor)) return Forbid();

        if (paper.Status is ExamWorkflowStatuses.Approved or ExamWorkflowStatuses.Published or ExamWorkflowStatuses.Locked
            or ExamWorkflowStatuses.Submitted)
        {
            TempData["Error"] = "Submitted, approved, published, or locked papers cannot be deleted. Archive instead.";
            return RedirectToAction(nameof(Index));
        }

        var status = paper.Status;
        _context.ExamPapers.Remove(paper);
        await _context.SaveChangesAsync();
        await _audit.LogAsync("ExamPaper", id, "Deleted", status, "Deleted", actor);
        await _teacherAudit.LogAsync(teacher.Id, "ExamPaperDeleted", nameof(ExamPaper), id, null, actor);
        TempData["Success"] = "Paper deleted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> AddFromBank(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await _context.ExamPapers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (paper is null) return NotFound();
        if (!IsOwned(paper, actor)) return Forbid();
        if (!TeacherCanEditStatus(paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var questions = await _context.QuestionBankItems.AsNoTracking()
            .Where(q => q.CreatedBy == actor
                        && !q.IsArchived
                        && q.ClassId == paper.ClassId
                        && q.SubjectId == paper.SubjectId)
            .OrderByDescending(q => q.CreatedAt)
            .Take(100)
            .Select(q => new { q.Id, Preview = q.QuestionText.Length > 80 ? q.QuestionText.Substring(0, 80) + "…" : q.QuestionText, q.Marks, q.QuestionType })
            .ToListAsync();

        ViewBag.PaperId = id;
        ViewBag.PaperTitle = paper.PaperTitle;
        ViewBag.Questions = questions;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddFromBank(int id, int questionBankItemId, int? sectionId)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        var paper = await _context.ExamPapers
            .Include(p => p.Sections).ThenInclude(s => s.Questions)
            .FirstOrDefaultAsync(p => p.Id == id && p.CreatedBy == actor);
        if (paper is null) return NotFound();
        if (!TeacherCanEditStatus(paper.Status))
        {
            TempData["Error"] = "Paper is locked for editing.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var question = await _context.QuestionBankItems
            .Include(q => q.Options)
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == questionBankItemId && q.CreatedBy == actor);
        if (question is null) return NotFound();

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
            await _context.SaveChangesAsync();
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
        await _context.SaveChangesAsync();
        section.TotalMarks = section.Questions.Sum(q => q.Marks);
        paper.TotalMarks = paper.Sections.Sum(s => s.TotalMarks);
        paper.ModifiedAt = DateTime.UtcNow;
        paper.ModifiedBy = actor;
        await _context.SaveChangesAsync();

        TempData["Success"] = "Question added from bank.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    private IQueryable<ExamPaper> ScopedPapersQuery(int teacherId, string actor) =>
        _context.ExamPapers.Where(p =>
            p.CreatedBy == actor
            || (p.Status != ExamWorkflowStatuses.Draft
                && _context.TeacherClassSubjects.Any(a =>
                    a.TeacherId == teacherId
                    && a.ClassId == p.ClassId
                    && a.SubjectId == p.SubjectId
                    && a.Status == RecordStatus.Active)));

    private static bool IsOwned(ExamPaper paper, string actor) =>
        string.Equals(paper.CreatedBy, actor, StringComparison.OrdinalIgnoreCase);

    private static bool TeacherCanEditStatus(string? status) =>
        ExamWorkflowStatuses.IsEditable(status)
        || string.Equals(status, ExamWorkflowStatuses.Submitted, StringComparison.OrdinalIgnoreCase);

    private async Task<bool> CanViewAsync(int teacherId, ExamPaper paper, string actor)
    {
        if (IsOwned(paper, actor)) return true;
        if (paper.Status == ExamWorkflowStatuses.Draft) return false;
        if (paper.Status is not (ExamWorkflowStatuses.Approved or ExamWorkflowStatuses.Submitted
            or ExamWorkflowStatuses.Published or ExamWorkflowStatuses.Locked or ExamWorkflowStatuses.UnderReview))
            return false;
        return await TeacherAuthorization.IsAssignedAsync(_context, teacherId, paper.ClassId, paper.SubjectId);
    }

    private string ActorName(Teacher teacher) =>
        teacher.UserName ?? User.Identity?.Name ?? string.Empty;

    private async Task<Teacher?> RequireTeacherAsync() =>
        await _teacherContext.GetCurrentTeacherAsync(User);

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
        if (paper is null) return;
        paper.TotalMarks = paper.Sections.Sum(s => s.TotalMarks);
        await _context.SaveChangesAsync();
    }

    private static void NormalizePaper(ExamPaper model)
    {
        if (model.Language is not PaperLanguages.Mixed)
            model.TextDirection = PaperLanguages.DefaultDirection(model.Language);
    }

    private async Task ValidatePaperAsync(int teacherId, ExamPaper model, int? excludeId = null)
    {
        if (model.PassingMarks > model.TotalMarks && model.TotalMarks > 0)
            ModelState.AddModelError(nameof(model.PassingMarks), "Passing marks cannot exceed total marks.");

        if (!await TeacherAuthorization.IsAssignedAsync(_context, teacherId, model.ClassId, model.SubjectId))
            ModelState.AddModelError(string.Empty, "You are not authorized to access this class/subject.");

        var linked = await _context.ClassSubjects.AnyAsync(cs =>
            cs.ClassId == model.ClassId && cs.SubjectId == model.SubjectId);
        if (!linked)
            ModelState.AddModelError(nameof(model.SubjectId), "Subject must be assigned to the selected class.");

        if (!string.IsNullOrWhiteSpace(model.PaperCode))
        {
            var codeExists = await _context.ExamPapers.AnyAsync(p =>
                p.PaperCode == model.PaperCode && (!excludeId.HasValue || p.Id != excludeId.Value));
            if (codeExists)
                ModelState.AddModelError(nameof(model.PaperCode), "Paper code already exists.");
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

    private async Task<IActionResult> EditWithQuestionFormAsync(int teacherId, int paperId, ExamPaperQuestionFormViewModel form)
    {
        var full = await _context.ExamPapers
            .Include(p => p.Sections.OrderBy(s => s.DisplayOrder))
                .ThenInclude(s => s.Questions.OrderBy(q => q.DisplayOrder))
            .FirstAsync(p => p.Id == paperId);
        await PopulateLookupsAsync(teacherId, full);
        ViewBag.QuestionForm = form;
        ViewBag.CanEdit = TeacherCanEditStatus(full.Status);
        return View(nameof(Edit), full);
    }

    private void ValidateQuestionForm(ExamPaperQuestionFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.QuestionText))
            ModelState.AddModelError(nameof(model.QuestionText), "Question is required.");

        if (model.Marks <= 0)
            ModelState.AddModelError(nameof(model.Marks), "Marks must be greater than zero.");

        if (!model.IsMultipleChoice) return;

        if (string.IsNullOrWhiteSpace(model.OptionDisplayType)
            || !McqOptionDisplayTypes.IsValid(model.OptionDisplayType))
            ModelState.AddModelError(nameof(model.OptionDisplayType), "Option Display Type is required.");

        if (string.IsNullOrWhiteSpace(model.OptionAlignment)
            || !McqOptionAlignments.IsValid(model.OptionAlignment))
            ModelState.AddModelError(nameof(model.OptionAlignment), "Option Alignment is required.");

        ExamPaperQuestionOptionsSerializer.EnsureFourOptions(model.Options);
        if (model.Options.Any(o => string.IsNullOrWhiteSpace(o.OptionText)))
            ModelState.AddModelError(nameof(model.Options), "All four options are required for a multiple-choice question.");

        if (!model.CorrectOptionIndex.HasValue
            || model.CorrectOptionIndex.Value < 0
            || model.CorrectOptionIndex.Value > 3)
            ModelState.AddModelError(nameof(model.CorrectOptionIndex), "Please select the correct answer.");

        var normalized = model.Options
            .Select(o => (o.OptionText ?? string.Empty).Trim().ToLowerInvariant())
            .Where(t => t.Length > 0)
            .ToList();
        if (normalized.Count != normalized.Distinct().Count())
            ModelState.AddModelError(nameof(model.Options), "Options must not be duplicated.");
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

    private async Task PopulateLookupsAsync(int teacherId, ExamPaper model)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        ViewBag.Classes = new SelectList(
            assignments.GroupBy(a => a.ClassId).Select(g => g.First())
                .Select(a => new { a.ClassId, Name = TeacherAuthorization.FormatClass(a.Class) }),
            "ClassId", "Name", model.ClassId);

        var subjects = model.ClassId > 0
            ? assignments.Where(a => a.ClassId == model.ClassId).GroupBy(a => a.SubjectId).Select(g => g.First())
                .Select(a => a.Subject!).OrderBy(s => s.Name).ToList()
            : assignments.GroupBy(a => a.SubjectId).Select(g => g.First())
                .Select(a => a.Subject!).OrderBy(s => s.Name).ToList();

        ViewBag.Subjects = new SelectList(subjects, "Id", "Name", model.SubjectId);
        ViewBag.AssessmentTypes = new SelectList(
            await _context.AssessmentTypes.Where(t => t.Status == RecordStatus.Active)
                .OrderBy(t => t.DisplayOrder).ToListAsync(),
            "Id", "Name", model.AssessmentTypeId);
        ViewBag.Languages = new SelectList(PaperLanguages.All, model.Language);
        ViewBag.QuestionTypes = new SelectList(QuestionTypes.All);
        ViewBag.OptionDisplayTypes = new SelectList(
            McqOptionDisplayTypes.Choices.Select(c => new { c.Value, c.Text }),
            "Value", "Text");
        ViewBag.OptionAlignments = new SelectList(
            McqOptionAlignments.Choices.Select(c => new { c.Value, c.Text }),
            "Value", "Text");
    }

    private async Task FillFilterAsync(int teacherId, TeacherExamPaperFilterViewModel filter)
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
        filter.Languages = PaperLanguages.All.Select(l => new SelectListItem(l, l, l == filter.Language)).ToList();
        filter.Statuses = ExamWorkflowStatuses.All.Select(s => new SelectListItem(s, s, s == filter.Status)).ToList();
    }
}
