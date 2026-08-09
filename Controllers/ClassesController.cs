using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class ClassesController : Controller
{
    private readonly ApplicationDbContext _context;

    public ClassesController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var classes = await _context.Classes
            .Include(c => c.ClassSubjects)
                .ThenInclude(cs => cs.Subject)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Section)
            .ToListAsync();
        return View(classes);
    }

    public IActionResult Create()
    {
        return View(new SchoolClass());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SchoolClass model)
    {
        if (await IsDuplicateAsync(model))
        {
            ModelState.AddModelError(string.Empty, "A class with the same name and section already exists.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        model.Status = string.IsNullOrWhiteSpace(model.Status) ? RecordStatus.Active : model.Status;
        model.CreatedAt = DateTime.UtcNow;
        _context.Classes.Add(model);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Class added successfully.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var schoolClass = await _context.Classes.FindAsync(id);
        if (schoolClass is null)
        {
            return NotFound();
        }

        return View(schoolClass);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SchoolClass model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (await IsDuplicateAsync(model, id))
        {
            ModelState.AddModelError(string.Empty, "A class with the same name and section already exists.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var existing = await _context.Classes.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        existing.Name = model.Name;
        existing.Section = model.Section;
        existing.Description = model.Description;
        existing.Status = model.Status;
        existing.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["Success"] = "Class updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var schoolClass = await _context.Classes
            .Include(c => c.ClassSubjects)
                .ThenInclude(cs => cs.Subject)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (schoolClass is null)
        {
            return NotFound();
        }

        return View(schoolClass);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var schoolClass = await _context.Classes.FindAsync(id);
        if (schoolClass is null)
        {
            return NotFound();
        }

        var hasStudents = await _context.Students.AnyAsync(s => s.ClassId == id);
        var hasMarks = await _context.Marks.AnyAsync(m => m.ClassId == id);
        var hasAssessments = await _context.Assessments.AnyAsync(a => a.ClassId == id);
        if (hasStudents || hasMarks || hasAssessments)
        {
            TempData["Error"] = "Cannot delete a class that has students, assessments, or marks. Deactivate it instead.";
            return RedirectToAction(nameof(Index));
        }

        _context.Classes.Remove(schoolClass);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Class deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> IsDuplicateAsync(SchoolClass model, int? excludeId = null)
    {
        return await _context.Classes.AnyAsync(c =>
            c.Name == model.Name &&
            c.Section == model.Section &&
            (!excludeId.HasValue || c.Id != excludeId.Value));
    }
}
