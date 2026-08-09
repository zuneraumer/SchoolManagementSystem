using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class AssessmentTypesController : Controller
{
    private readonly ApplicationDbContext _context;

    public AssessmentTypesController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var items = await _context.AssessmentTypes
            .OrderBy(t => t.DisplayOrder)
            .ThenBy(t => t.Name)
            .ToListAsync();
        return View(items);
    }

    public IActionResult Create()
    {
        return View(new AssessmentType
        {
            Status = RecordStatus.Active,
            IncludedInFinalResult = true,
            DefaultMaxMarks = 100,
            DefaultPassingMarks = 40
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AssessmentType model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        model.CreatedAt = DateTime.UtcNow;
        _context.AssessmentTypes.Add(model);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Assessment type created.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var item = await _context.AssessmentTypes.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AssessmentType model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        await ValidateAsync(model, id);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var existing = await _context.AssessmentTypes.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        existing.Name = model.Name;
        existing.Category = model.Category;
        existing.DefaultMaxMarks = model.DefaultMaxMarks;
        existing.DefaultPassingMarks = model.DefaultPassingMarks;
        existing.DefaultWeightage = model.DefaultWeightage;
        existing.IncludedInFinalResult = model.IncludedInFinalResult;
        existing.DisplayOrder = model.DisplayOrder;
        existing.Status = model.Status;
        existing.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["Success"] = "Assessment type updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.AssessmentTypes.FindAsync(id);
        if (item is null)
        {
            return NotFound();
        }

        if (await _context.Assessments.AnyAsync(a => a.AssessmentTypeId == id)
            || await _context.ExamPapers.AnyAsync(p => p.AssessmentTypeId == id))
        {
            TempData["Error"] = "Cannot delete a type that is in use. Deactivate it instead.";
            return RedirectToAction(nameof(Index));
        }

        _context.AssessmentTypes.Remove(item);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Assessment type deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(AssessmentType model, int? excludeId = null)
    {
        if (model.DefaultPassingMarks > model.DefaultMaxMarks)
        {
            ModelState.AddModelError(nameof(model.DefaultPassingMarks),
                "Passing marks cannot exceed maximum marks.");
        }

        if (model.DefaultWeightage is < 0 or > 100)
        {
            ModelState.AddModelError(nameof(model.DefaultWeightage), "Weightage must be between 0 and 100.");
        }

        var duplicate = await _context.AssessmentTypes.AnyAsync(t =>
            t.Name == model.Name && (!excludeId.HasValue || t.Id != excludeId.Value));
        if (duplicate)
        {
            ModelState.AddModelError(nameof(model.Name), "An assessment type with this name already exists.");
        }
    }
}
