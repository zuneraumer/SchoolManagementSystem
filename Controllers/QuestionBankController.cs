using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class QuestionBankController : Controller
{
    private readonly ApplicationDbContext _context;

    public QuestionBankController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int? subjectId, string? language, string? questionType, string? q)
    {
        await PopulateFiltersAsync(subjectId, language, questionType);

        var query = _context.QuestionBankItems
            .Include(i => i.Subject)
            .Include(i => i.Class)
            .Where(i => !i.IsArchived)
            .AsQueryable();

        if (subjectId.HasValue)
        {
            query = query.Where(i => i.SubjectId == subjectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            query = query.Where(i => i.Language == language);
        }

        if (!string.IsNullOrWhiteSpace(questionType))
        {
            query = query.Where(i => i.QuestionType == questionType);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(i => i.QuestionText.Contains(q)
                || (i.Chapter != null && i.Chapter.Contains(q))
                || (i.Topic != null && i.Topic.Contains(q)));
        }

        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Take(200)
            .ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Create()
    {
        var model = new QuestionBankItem
        {
            Language = PaperLanguages.English,
            TextDirection = "ltr",
            QuestionType = QuestionTypes.ShortAnswer,
            Marks = 1,
            Difficulty = "Medium"
        };
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(QuestionBankItem model)
    {
        NormalizeDirection(model);
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        model.CreatedBy = User.Identity?.Name;
        model.CreatedAt = DateTime.UtcNow;
        _context.QuestionBankItems.Add(model);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Question added to bank.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var item = await _context.QuestionBankItems.FindAsync(id);
        if (item is null)
        {
            return NotFound();
        }

        await PopulateLookupsAsync(item);
        return View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, QuestionBankItem model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        NormalizeDirection(model);
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        var existing = await _context.QuestionBankItems.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        existing.ClassId = model.ClassId;
        existing.SubjectId = model.SubjectId;
        existing.QuestionType = model.QuestionType;
        existing.QuestionText = model.QuestionText;
        existing.Language = model.Language;
        existing.TextDirection = model.TextDirection;
        existing.Marks = model.Marks;
        existing.Difficulty = model.Difficulty;
        existing.Chapter = model.Chapter;
        existing.Topic = model.Topic;
        existing.CorrectAnswer = model.CorrectAnswer;
        existing.ModelAnswer = model.ModelAnswer;
        existing.Explanation = model.Explanation;
        existing.TeacherNotes = model.TeacherNotes;
        existing.IsMandatory = model.IsMandatory;
        existing.ModifiedBy = User.Identity?.Name;
        existing.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["Success"] = "Question updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        var item = await _context.QuestionBankItems.FindAsync(id);
        if (item is null)
        {
            return NotFound();
        }

        item.IsArchived = true;
        item.ModifiedBy = User.Identity?.Name;
        item.ModifiedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["Success"] = "Question archived.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicate(int id)
    {
        var item = await _context.QuestionBankItems
            .Include(i => i.Options)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (item is null)
        {
            return NotFound();
        }

        var copy = new QuestionBankItem
        {
            ClassId = item.ClassId,
            SubjectId = item.SubjectId,
            QuestionType = item.QuestionType,
            QuestionText = item.QuestionText + " (Copy)",
            Language = item.Language,
            TextDirection = item.TextDirection,
            Marks = item.Marks,
            Difficulty = item.Difficulty,
            Chapter = item.Chapter,
            Topic = item.Topic,
            CorrectAnswer = item.CorrectAnswer,
            ModelAnswer = item.ModelAnswer,
            Explanation = item.Explanation,
            TeacherNotes = item.TeacherNotes,
            IsMandatory = item.IsMandatory,
            CreatedBy = User.Identity?.Name,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var opt in item.Options.OrderBy(o => o.DisplayOrder))
        {
            copy.Options.Add(new QuestionOption
            {
                OptionKey = opt.OptionKey,
                OptionText = opt.OptionText,
                IsCorrect = opt.IsCorrect,
                DisplayOrder = opt.DisplayOrder
            });
        }

        _context.QuestionBankItems.Add(copy);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Question duplicated.";
        return RedirectToAction(nameof(Edit), new { id = copy.Id });
    }

    private static void NormalizeDirection(QuestionBankItem model)
    {
        if (string.IsNullOrWhiteSpace(model.TextDirection)
            || model.Language is not PaperLanguages.Mixed)
        {
            model.TextDirection = PaperLanguages.DefaultDirection(model.Language);
        }
    }

    private async Task PopulateLookupsAsync(QuestionBankItem model)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(), "Id", "Name", model.ClassId);
        ViewBag.Subjects = new SelectList(
            await _context.Subjects.OrderBy(s => s.Name).ToListAsync(), "Id", "Name", model.SubjectId);
        ViewBag.Languages = new SelectList(PaperLanguages.All, model.Language);
        ViewBag.QuestionTypes = new SelectList(QuestionTypes.All, model.QuestionType);
        ViewBag.Difficulties = new SelectList(new[] { "Easy", "Medium", "Hard" }, model.Difficulty);
    }

    private async Task PopulateFiltersAsync(int? subjectId, string? language, string? questionType)
    {
        ViewBag.Subjects = new SelectList(
            await _context.Subjects.OrderBy(s => s.Name).ToListAsync(), "Id", "Name", subjectId);
        ViewBag.Languages = new SelectList(PaperLanguages.All, language);
        ViewBag.QuestionTypes = new SelectList(QuestionTypes.All, questionType);
        ViewBag.SelectedSubjectId = subjectId;
        ViewBag.SelectedLanguage = language;
        ViewBag.SelectedQuestionType = questionType;
    }
}
