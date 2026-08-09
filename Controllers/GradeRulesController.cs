using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class GradeRulesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IMemoryCache _cache;

    public GradeRulesController(ApplicationDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IActionResult> Index()
    {
        var items = await _context.GradeRules
            .OrderBy(g => g.DisplayOrder)
            .ThenByDescending(g => g.MinPercentage)
            .ToListAsync();
        return View(items);
    }

    public IActionResult Create() =>
        View(new GradeRule { ResultStatus = "Pass", IsActive = true, MaxPercentage = 100 });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(GradeRule model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        _context.GradeRules.Add(model);
        await _context.SaveChangesAsync();
        _cache.Remove("grade-rules-active");
        TempData["Success"] = "Grade rule created.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var item = await _context.GradeRules.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, GradeRule model)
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

        var existing = await _context.GradeRules.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        existing.GradeName = model.GradeName;
        existing.MinPercentage = model.MinPercentage;
        existing.MaxPercentage = model.MaxPercentage;
        existing.GradePoint = model.GradePoint;
        existing.ResultStatus = model.ResultStatus;
        existing.Remarks = model.Remarks;
        existing.BadgeColor = model.BadgeColor;
        existing.DisplayOrder = model.DisplayOrder;
        existing.IsActive = model.IsActive;
        await _context.SaveChangesAsync();
        _cache.Remove("grade-rules-active");

        TempData["Success"] = "Grade rule updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.GradeRules.FindAsync(id);
        if (item is null)
        {
            return NotFound();
        }

        _context.GradeRules.Remove(item);
        await _context.SaveChangesAsync();
        _cache.Remove("grade-rules-active");
        TempData["Success"] = "Grade rule deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(GradeRule model, int? excludeId = null)
    {
        if (model.MinPercentage > model.MaxPercentage)
        {
            ModelState.AddModelError(nameof(model.MinPercentage), "Minimum percentage cannot exceed maximum.");
        }

        if (model.MinPercentage is < 0 or > 100 || model.MaxPercentage is < 0 or > 100)
        {
            ModelState.AddModelError(string.Empty, "Percentages must be between 0 and 100.");
        }

        var duplicateName = await _context.GradeRules.AnyAsync(g =>
            g.GradeName == model.GradeName && (!excludeId.HasValue || g.Id != excludeId.Value));
        if (duplicateName)
        {
            ModelState.AddModelError(nameof(model.GradeName), "Grade name already exists.");
        }

        var others = await _context.GradeRules
            .Where(g => g.IsActive && (!excludeId.HasValue || g.Id != excludeId.Value))
            .ToListAsync();

        if (model.IsActive && others.Any(g => RangesOverlap(model.MinPercentage, model.MaxPercentage, g.MinPercentage, g.MaxPercentage)))
        {
            ModelState.AddModelError(string.Empty, "Active grade ranges must not overlap.");
        }
    }

    private static bool RangesOverlap(decimal aMin, decimal aMax, decimal bMin, decimal bMax) =>
        aMin <= bMax && bMin <= aMax;
}
