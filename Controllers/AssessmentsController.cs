using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Services.Exam;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class AssessmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IExamAuditService _audit;

    public AssessmentsController(ApplicationDbContext context, IExamAuditService audit)
    {
        _context = context;
        _audit = audit;
    }

    public async Task<IActionResult> Index(int? classId)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(),
            "Id", "Name", classId);

        var query = _context.Assessments
            .Include(a => a.Class)
            .Include(a => a.Subject)
            .Include(a => a.AssessmentTypeRef)
            .AsQueryable();

        if (classId.HasValue)
        {
            query = query.Where(a => a.ClassId == classId.Value);
        }

        ViewBag.SelectedClassId = classId;
        var items = await query
            .OrderByDescending(a => a.AssessmentDate)
            .ThenBy(a => a.Name)
            .ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Create(int? classId)
    {
        var model = new Assessment
        {
            ClassId = classId ?? 0,
            MaxMarks = 100,
            PassingMarks = 40,
            AssessmentDate = DateTime.Today,
            Status = RecordStatus.Active,
            AssessmentType = "Exam",
            MarksWorkflowStatus = ExamWorkflowStatuses.Draft,
            IncludedInFinalResult = true
        };
        await PopulateLookupsAsync(model.ClassId, model.SubjectId, model.AssessmentTypeId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Assessment model)
    {
        await ApplyTypeDefaultsAsync(model);
        ModelState.Remove(nameof(model.AssessmentType));
        if (string.IsNullOrWhiteSpace(model.AssessmentType))
        {
            model.AssessmentType = "Exam";
        }

        await ValidateAssignmentAsync(model);

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model.ClassId, model.SubjectId, model.AssessmentTypeId);
            return View(model);
        }

        model.MarksWorkflowStatus = ExamWorkflowStatuses.Draft;
        model.CreatedAt = DateTime.UtcNow;
        _context.Assessments.Add(model);
        await _context.SaveChangesAsync();
        await _audit.LogAsync("Assessment", model.Id, "Created", null, model.MarksWorkflowStatus, User.Identity?.Name);
        TempData["Success"] = "Assessment created successfully.";
        return RedirectToAction(nameof(Index), new { classId = model.ClassId });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var assessment = await _context.Assessments.FindAsync(id);
        if (assessment is null)
        {
            return NotFound();
        }

        await PopulateLookupsAsync(assessment.ClassId, assessment.SubjectId, assessment.AssessmentTypeId);
        return View(assessment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Assessment model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        await ApplyTypeDefaultsAsync(model, applyDefaults: false);
        ModelState.Remove(nameof(model.AssessmentType));
        if (string.IsNullOrWhiteSpace(model.AssessmentType))
        {
            model.AssessmentType = "Exam";
        }

        await ValidateAssignmentAsync(model, id);

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model.ClassId, model.SubjectId, model.AssessmentTypeId);
            return View(model);
        }

        var existing = await _context.Assessments.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        if (existing.MarksWorkflowStatus is ExamWorkflowStatuses.Locked)
        {
            TempData["Error"] = "Locked assessments cannot be edited. Reopen marks first.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        existing.Name = model.Name;
        existing.AssessmentType = model.AssessmentType;
        existing.AssessmentTypeId = model.AssessmentTypeId;
        existing.ClassId = model.ClassId;
        existing.SubjectId = model.SubjectId;
        existing.AcademicYear = model.AcademicYear;
        existing.Term = model.Term;
        existing.MaxMarks = model.MaxMarks;
        existing.PassingMarks = model.PassingMarks;
        existing.Weightage = model.Weightage;
        existing.IncludedInFinalResult = model.IncludedInFinalResult;
        existing.AssessmentDate = model.AssessmentDate;
        existing.ResultPublicationDate = model.ResultPublicationDate;
        existing.DisplayOrder = model.DisplayOrder;
        existing.Status = model.Status;
        existing.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["Success"] = "Assessment updated successfully.";
        return RedirectToAction(nameof(Index), new { classId = model.ClassId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMarksStatus(int id, string actionName)
    {
        var assessment = await _context.Assessments.FindAsync(id);
        if (assessment is null)
        {
            return NotFound();
        }

        var previous = assessment.MarksWorkflowStatus;
        var next = actionName switch
        {
            "Submit" when ExamWorkflowStatuses.IsEditable(previous) => ExamWorkflowStatuses.Submitted,
            "Approve" when previous is ExamWorkflowStatuses.Submitted or ExamWorkflowStatuses.UnderReview or ExamWorkflowStatuses.ChangesRequested
                => ExamWorkflowStatuses.Approved,
            "RequestChanges" when previous is ExamWorkflowStatuses.Submitted or ExamWorkflowStatuses.UnderReview or ExamWorkflowStatuses.Approved
                => ExamWorkflowStatuses.ChangesRequested,
            "Publish" when previous is ExamWorkflowStatuses.Approved or ExamWorkflowStatuses.Submitted
                => ExamWorkflowStatuses.Published,
            "Lock" when previous is ExamWorkflowStatuses.Published or ExamWorkflowStatuses.Approved
                => ExamWorkflowStatuses.Locked,
            "Reopen" when previous is ExamWorkflowStatuses.Locked or ExamWorkflowStatuses.Published or ExamWorkflowStatuses.Approved
                => ExamWorkflowStatuses.ChangesRequested,
            _ => null
        };

        if (next is null)
        {
            TempData["Error"] = $"Cannot {actionName} marks in status {previous}.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        assessment.MarksWorkflowStatus = next;
        assessment.UpdatedAt = DateTime.UtcNow;
        if (next == ExamWorkflowStatuses.Published)
        {
            assessment.ResultPublicationDate ??= DateTime.Today;
        }

        var markStatuses = await _context.Marks.Where(m => m.AssessmentId == id).ToListAsync();
        foreach (var mark in markStatuses)
        {
            mark.WorkflowStatus = next;
            mark.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        await _audit.LogAsync("Assessment", id, actionName, previous, next, User.Identity?.Name);
        TempData["Success"] = $"Marks status updated to {next}.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var assessment = await _context.Assessments
            .Include(a => a.Class)
            .Include(a => a.Subject)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (assessment is null)
        {
            return NotFound();
        }

        ViewBag.HasMarks = await _context.Marks.AnyAsync(m => m.AssessmentId == id);
        return View(assessment);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var assessment = await _context.Assessments.FindAsync(id);
        if (assessment is null)
        {
            return NotFound();
        }

        if (await _context.Marks.AnyAsync(m => m.AssessmentId == id))
        {
            TempData["Error"] = "Cannot delete an assessment that already has marks. Deactivate it instead.";
            return RedirectToAction(nameof(Index), new { classId = assessment.ClassId });
        }

        var classId = assessment.ClassId;
        _context.Assessments.Remove(assessment);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Assessment deleted successfully.";
        return RedirectToAction(nameof(Index), new { classId });
    }

    [HttpGet]
    public async Task<IActionResult> GetSubjectsByClass(int classId)
    {
        var subjects = await _context.ClassSubjects
            .Where(cs => cs.ClassId == classId)
            .Select(cs => cs.Subject!)
            .OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.MaxMarks })
            .ToListAsync();
        return Json(subjects);
    }

    [HttpGet]
    public async Task<IActionResult> GetAssessmentType(int id)
    {
        var type = await _context.AssessmentTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
        if (type is null)
        {
            return NotFound();
        }

        return Json(new
        {
            type.Name,
            type.DefaultMaxMarks,
            type.DefaultPassingMarks,
            type.DefaultWeightage,
            type.IncludedInFinalResult
        });
    }

    private async Task ApplyTypeDefaultsAsync(Assessment model, bool applyDefaults = true)
    {
        if (!model.AssessmentTypeId.HasValue)
        {
            return;
        }

        var type = await _context.AssessmentTypes.FindAsync(model.AssessmentTypeId.Value);
        if (type is null)
        {
            return;
        }

        model.AssessmentType = type.Name;
        if (applyDefaults)
        {
            if (model.MaxMarks <= 0)
            {
                model.MaxMarks = type.DefaultMaxMarks;
            }

            if (model.PassingMarks <= 0)
            {
                model.PassingMarks = type.DefaultPassingMarks;
            }

            if (model.Weightage <= 0)
            {
                model.Weightage = type.DefaultWeightage;
            }

            model.IncludedInFinalResult = type.IncludedInFinalResult;
        }
    }

    private async Task PopulateLookupsAsync(int classId, int subjectId, int? assessmentTypeId)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(),
            "Id", "Name", classId);

        var subjects = classId > 0
            ? await _context.ClassSubjects
                .Where(cs => cs.ClassId == classId)
                .Select(cs => cs.Subject!)
                .OrderBy(s => s.Name)
                .ToListAsync()
            : [];

        ViewBag.Subjects = new SelectList(subjects, "Id", "Name", subjectId);
        ViewBag.StatusOptions = new SelectList(RecordStatus.All, selectedValue: RecordStatus.Active);
        ViewBag.AssessmentTypes = new SelectList(
            await _context.AssessmentTypes.Where(t => t.Status == RecordStatus.Active)
                .OrderBy(t => t.DisplayOrder).ToListAsync(),
            "Id", "Name", assessmentTypeId);
        ViewBag.TypeOptions = new SelectList(new[] { "Exam", "Quiz", "Assignment", "Practical", "Other" });
    }

    private async Task ValidateAssignmentAsync(Assessment model, int? excludeId = null)
    {
        if (model.PassingMarks > model.MaxMarks)
        {
            ModelState.AddModelError(nameof(model.PassingMarks), "Passing marks cannot exceed maximum marks.");
        }

        if (model.Weightage is < 0 or > 100)
        {
            ModelState.AddModelError(nameof(model.Weightage), "Weightage must be between 0 and 100.");
        }

        var linked = await _context.ClassSubjects.AnyAsync(cs =>
            cs.ClassId == model.ClassId && cs.SubjectId == model.SubjectId);
        if (!linked)
        {
            ModelState.AddModelError(nameof(model.SubjectId), "Subject must be assigned to the selected class.");
        }

        var duplicate = await _context.Assessments.AnyAsync(a =>
            a.ClassId == model.ClassId &&
            a.SubjectId == model.SubjectId &&
            a.Name == model.Name &&
            (!excludeId.HasValue || a.Id != excludeId.Value));

        if (duplicate)
        {
            ModelState.AddModelError(nameof(model.Name), "An assessment with this name already exists for the class and subject.");
        }
    }
}
