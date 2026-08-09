using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class SubjectsController : Controller
{
    private readonly ApplicationDbContext _context;

    public SubjectsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int? classId)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(),
            "Id", "Name", classId);

        var query = _context.Subjects
            .Include(s => s.ClassSubjects)
                .ThenInclude(cs => cs.Class)
            .AsQueryable();

        if (classId.HasValue)
        {
            query = query.Where(s => s.ClassSubjects.Any(cs => cs.ClassId == classId.Value));
        }

        ViewBag.SelectedClassId = classId;
        var subjects = await query.OrderBy(s => s.Name).ToListAsync();
        return View(subjects);
    }

    public async Task<IActionResult> Create(int? classId)
    {
        var model = new SubjectFormViewModel
        {
            MaxMarks = 100,
            Status = RecordStatus.Active,
            SelectedClassIds = classId.HasValue ? [classId.Value] : []
        };
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SubjectFormViewModel model)
    {
        if (model.SelectedClassIds.Count == 0)
        {
            ModelState.AddModelError(nameof(model.SelectedClassIds), "Assign at least one class.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        var subject = new Subject
        {
            Name = model.Name,
            Code = model.Code,
            Description = model.Description,
            MaxMarks = model.MaxMarks,
            Status = model.Status,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var classId in model.SelectedClassIds.Distinct())
        {
            subject.ClassSubjects.Add(new ClassSubject { ClassId = classId });
        }

        _context.Subjects.Add(subject);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Subject added successfully.";
        return RedirectToAction(nameof(Index), new { classId = model.SelectedClassIds.FirstOrDefault() });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var subject = await _context.Subjects
            .Include(s => s.ClassSubjects)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (subject is null)
        {
            return NotFound();
        }

        var model = new SubjectFormViewModel
        {
            Id = subject.Id,
            Name = subject.Name,
            Code = subject.Code,
            Description = subject.Description,
            MaxMarks = subject.MaxMarks,
            Status = subject.Status,
            SelectedClassIds = subject.ClassSubjects.Select(cs => cs.ClassId).ToList()
        };
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SubjectFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (model.SelectedClassIds.Count == 0)
        {
            ModelState.AddModelError(nameof(model.SelectedClassIds), "Assign at least one class.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        var subject = await _context.Subjects
            .Include(s => s.ClassSubjects)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (subject is null)
        {
            return NotFound();
        }

        subject.Name = model.Name;
        subject.Code = model.Code;
        subject.Description = model.Description;
        subject.MaxMarks = model.MaxMarks;
        subject.Status = model.Status;
        subject.UpdatedAt = DateTime.UtcNow;

        _context.ClassSubjects.RemoveRange(subject.ClassSubjects);
        foreach (var classId in model.SelectedClassIds.Distinct())
        {
            subject.ClassSubjects.Add(new ClassSubject
            {
                ClassId = classId,
                SubjectId = subject.Id
            });
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = "Subject updated successfully.";
        return RedirectToAction(nameof(Index), new { classId = model.SelectedClassIds.FirstOrDefault() });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var subject = await _context.Subjects
            .Include(s => s.ClassSubjects)
                .ThenInclude(cs => cs.Class)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (subject is null)
        {
            return NotFound();
        }

        ViewBag.InUse = await IsSubjectInUseAsync(id);
        return View(subject);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var subject = await _context.Subjects.FindAsync(id);
        if (subject is null)
        {
            return NotFound();
        }

        if (await IsSubjectInUseAsync(id))
        {
            TempData["Error"] = "Cannot delete a subject that is used by students, assessments, or marks. Remove those records or set status to Inactive.";
            return RedirectToAction(nameof(Index));
        }

        var links = _context.ClassSubjects.Where(cs => cs.SubjectId == id);
        _context.ClassSubjects.RemoveRange(links);
        _context.Subjects.Remove(subject);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Subject deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateLookupsAsync(SubjectFormViewModel model)
    {
        model.Classes = await _context.Classes
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = string.IsNullOrEmpty(c.Section) ? c.Name : $"{c.Name} - {c.Section}",
                Selected = model.SelectedClassIds.Contains(c.Id)
            })
            .ToListAsync();

        model.StatusOptions = RecordStatus.All.Select(s => new SelectListItem
        {
            Value = s,
            Text = s,
            Selected = s == model.Status
        });
    }

    private async Task<bool> IsSubjectInUseAsync(int subjectId)
    {
        return await _context.StudentSubjects.AnyAsync(ss => ss.SubjectId == subjectId)
            || await _context.Marks.AnyAsync(m => m.SubjectId == subjectId)
            || await _context.Assessments.AnyAsync(a => a.SubjectId == subjectId);
    }
}
