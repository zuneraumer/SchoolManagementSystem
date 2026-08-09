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
public class MarksController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IGradeService _gradeService;

    public MarksController(ApplicationDbContext context, IGradeService gradeService)
    {
        _context = context;
        _gradeService = gradeService;
    }

    public async Task<IActionResult> Index(int? classId, int? subjectId, int? studentId, int? assessmentId)
    {
        ViewBag.Classes = new SelectList(await _context.Classes.OrderBy(c => c.Name).ToListAsync(), "Id", "Name", classId);
        ViewBag.SelectedClassId = classId;
        ViewBag.SelectedSubjectId = subjectId;
        ViewBag.SelectedStudentId = studentId;
        ViewBag.SelectedAssessmentId = assessmentId;

        var query = _context.Marks
            .Include(m => m.Class)
            .Include(m => m.Subject)
            .Include(m => m.Student)
            .Include(m => m.Assessment)
            .AsQueryable();

        if (classId.HasValue) query = query.Where(m => m.ClassId == classId.Value);
        if (subjectId.HasValue) query = query.Where(m => m.SubjectId == subjectId.Value);
        if (studentId.HasValue) query = query.Where(m => m.StudentId == studentId.Value);
        if (assessmentId.HasValue) query = query.Where(m => m.AssessmentId == assessmentId.Value);

        var marks = await query
            .OrderByDescending(m => m.Assessment!.AssessmentDate)
            .ThenBy(m => m.Student!.LastName)
            .ToListAsync();
        return View(marks);
    }

    public async Task<IActionResult> Create(int? classId)
    {
        var model = new MarkFormViewModel { ClassId = classId ?? 0 };
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MarkFormViewModel model)
    {
        var assessment = await ValidateMarkAsync(model);

        if (!ModelState.IsValid || assessment is null)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        var (percentage, grade, obtained) = await ComputeMarkAsync(model, assessment);
        var mark = new Mark
        {
            ClassId = model.ClassId,
            SubjectId = model.SubjectId,
            StudentId = model.StudentId,
            AssessmentId = model.AssessmentId,
            ObtainedMarks = obtained,
            Percentage = percentage,
            Grade = grade,
            IsAbsent = model.IsAbsent,
            IsExempted = model.IsExempted,
            IsNotApplicable = model.IsNotApplicable,
            Remarks = model.Remarks,
            TeacherComments = model.TeacherComments,
            WorkflowStatus = assessment.MarksWorkflowStatus,
            ExamName = assessment.Name,
            ExamDate = assessment.AssessmentDate,
            CreatedAt = DateTime.UtcNow
        };

        _context.Marks.Add(mark);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Marks saved successfully.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var mark = await _context.Marks.Include(m => m.Assessment).FirstOrDefaultAsync(m => m.Id == id);
        if (mark is null)
        {
            return NotFound();
        }

        if (mark.Assessment?.MarksWorkflowStatus == ExamWorkflowStatuses.Locked)
        {
            TempData["Error"] = "Locked marks cannot be edited. Reopen the assessment first.";
            return RedirectToAction(nameof(Index));
        }

        var model = new MarkFormViewModel
        {
            Id = mark.Id,
            ClassId = mark.ClassId,
            SubjectId = mark.SubjectId,
            StudentId = mark.StudentId,
            AssessmentId = mark.AssessmentId,
            ObtainedMarks = mark.ObtainedMarks,
            IsAbsent = mark.IsAbsent,
            IsExempted = mark.IsExempted,
            IsNotApplicable = mark.IsNotApplicable,
            Remarks = mark.Remarks,
            TeacherComments = mark.TeacherComments,
            Percentage = mark.Percentage,
            Grade = mark.Grade
        };

        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MarkFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var assessment = await ValidateMarkAsync(model, id);

        if (!ModelState.IsValid || assessment is null)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        var mark = await _context.Marks.FindAsync(id);
        if (mark is null)
        {
            return NotFound();
        }

        if (assessment.MarksWorkflowStatus == ExamWorkflowStatuses.Locked)
        {
            ModelState.AddModelError(string.Empty, "Locked marks cannot be edited.");
            await PopulateLookupsAsync(model);
            return View(model);
        }

        var (percentage, grade, obtained) = await ComputeMarkAsync(model, assessment);
        mark.ClassId = model.ClassId;
        mark.SubjectId = model.SubjectId;
        mark.StudentId = model.StudentId;
        mark.AssessmentId = model.AssessmentId;
        mark.ObtainedMarks = obtained;
        mark.Percentage = percentage;
        mark.Grade = grade;
        mark.IsAbsent = model.IsAbsent;
        mark.IsExempted = model.IsExempted;
        mark.IsNotApplicable = model.IsNotApplicable;
        mark.Remarks = model.Remarks;
        mark.TeacherComments = model.TeacherComments;
        mark.ExamName = assessment.Name;
        mark.ExamDate = assessment.AssessmentDate;
        mark.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        TempData["Success"] = "Marks updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var mark = await _context.Marks
            .Include(m => m.Class)
            .Include(m => m.Subject)
            .Include(m => m.Student)
            .Include(m => m.Assessment)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (mark is null)
        {
            return NotFound();
        }

        return View(mark);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var mark = await _context.Marks.Include(m => m.Assessment).FirstOrDefaultAsync(m => m.Id == id);
        if (mark is null)
        {
            return NotFound();
        }

        if (mark.Assessment?.MarksWorkflowStatus == ExamWorkflowStatuses.Locked)
        {
            TempData["Error"] = "Locked marks cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        _context.Marks.Remove(mark);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Marks deleted successfully.";
        return RedirectToAction(nameof(Index));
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
    public async Task<IActionResult> GetStudentsByClass(int classId)
    {
        var students = await _context.Students
            .Where(s => s.ClassId == classId && s.Status == RecordStatus.Active)
            .OrderBy(s => s.RollNumber)
            .Select(s => new { s.Id, Name = s.FirstName + " " + s.LastName + " (" + s.RollNumber + ")" })
            .ToListAsync();
        return Json(students);
    }

    [HttpGet]
    public async Task<IActionResult> GetAssessments(int classId, int subjectId)
    {
        var assessments = await _context.Assessments
            .Where(a => a.ClassId == classId && a.SubjectId == subjectId && a.Status == RecordStatus.Active)
            .OrderByDescending(a => a.AssessmentDate)
            .Select(a => new { a.Id, Name = a.Name + " (" + a.AssessmentType + ")", a.MaxMarks })
            .ToListAsync();
        return Json(assessments);
    }

    private async Task<(decimal Percentage, string Grade, decimal Obtained)> ComputeMarkAsync(
        MarkFormViewModel model, Assessment assessment)
    {
        var obtained = model.IsAbsent || model.IsExempted || model.IsNotApplicable ? 0 : model.ObtainedMarks;
        var percentage = model.IsAbsent || model.IsExempted || model.IsNotApplicable
            ? 0
            : _gradeService.CalculatePercentage(obtained, assessment.MaxMarks);
        var grade = model.IsAbsent ? "Abs"
            : model.IsExempted ? "Ex"
            : model.IsNotApplicable ? "NA"
            : await _gradeService.GetGradeAsync(percentage);
        return (percentage, grade, obtained);
    }

    private async Task PopulateLookupsAsync(MarkFormViewModel model)
    {
        model.Classes = await _context.Classes
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = string.IsNullOrEmpty(c.Section) ? c.Name : $"{c.Name} - {c.Section}",
                Selected = c.Id == model.ClassId
            })
            .ToListAsync();

        if (model.ClassId > 0)
        {
            model.Subjects = await _context.ClassSubjects
                .Where(cs => cs.ClassId == model.ClassId)
                .Select(cs => cs.Subject!)
                .OrderBy(s => s.Name)
                .Select(s => new SelectListItem
                {
                    Value = s.Id.ToString(),
                    Text = s.Name,
                    Selected = s.Id == model.SubjectId
                })
                .ToListAsync();

            model.Students = await _context.Students
                .Where(s => s.ClassId == model.ClassId)
                .OrderBy(s => s.RollNumber)
                .Select(s => new SelectListItem
                {
                    Value = s.Id.ToString(),
                    Text = s.FirstName + " " + s.LastName + " (" + s.RollNumber + ")",
                    Selected = s.Id == model.StudentId
                })
                .ToListAsync();

            if (model.SubjectId > 0)
            {
                model.Assessments = await _context.Assessments
                    .Where(a => a.ClassId == model.ClassId && a.SubjectId == model.SubjectId)
                    .OrderByDescending(a => a.AssessmentDate)
                    .Select(a => new SelectListItem
                    {
                        Value = a.Id.ToString(),
                        Text = a.Name + " (" + a.MaxMarks + ")",
                        Selected = a.Id == model.AssessmentId
                    })
                    .ToListAsync();

                var selected = await _context.Assessments.FindAsync(model.AssessmentId);
                model.MaxMarks = selected?.MaxMarks;
            }
            else
            {
                model.Assessments = Enumerable.Empty<SelectListItem>();
            }
        }
        else
        {
            model.Subjects = Enumerable.Empty<SelectListItem>();
            model.Students = Enumerable.Empty<SelectListItem>();
            model.Assessments = Enumerable.Empty<SelectListItem>();
        }
    }

    private async Task<Assessment?> ValidateMarkAsync(MarkFormViewModel model, int? excludeMarkId = null)
    {
        var linked = await _context.ClassSubjects.AnyAsync(cs =>
            cs.ClassId == model.ClassId && cs.SubjectId == model.SubjectId);
        if (!linked)
        {
            ModelState.AddModelError(nameof(model.SubjectId), "Subject must be assigned to the selected class.");
            return null;
        }

        var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == model.StudentId);
        if (student is null || student.ClassId != model.ClassId)
        {
            ModelState.AddModelError(nameof(model.StudentId), "Student must belong to the selected class.");
            return null;
        }

        var assessment = await _context.Assessments.FirstOrDefaultAsync(a => a.Id == model.AssessmentId);
        if (assessment is null || assessment.ClassId != model.ClassId || assessment.SubjectId != model.SubjectId)
        {
            ModelState.AddModelError(nameof(model.AssessmentId), "Assessment must match the selected class and subject.");
            return null;
        }

        if (assessment.MarksWorkflowStatus == ExamWorkflowStatuses.Locked)
        {
            ModelState.AddModelError(string.Empty, "Locked assessments cannot accept mark changes.");
            return null;
        }

        if (model.ObtainedMarks < 0)
        {
            ModelState.AddModelError(nameof(model.ObtainedMarks), "Obtained marks cannot be negative.");
        }

        if (!model.IsAbsent && !model.IsExempted && !model.IsNotApplicable
            && model.ObtainedMarks > assessment.MaxMarks)
        {
            ModelState.AddModelError(nameof(model.ObtainedMarks),
                $"Obtained marks cannot exceed maximum marks ({assessment.MaxMarks}).");
        }

        if (model.IsAbsent && model.ObtainedMarks > 0)
        {
            ModelState.AddModelError(nameof(model.ObtainedMarks), "Absent students should not have obtained marks.");
        }

        var duplicate = await _context.Marks.AnyAsync(m =>
            m.StudentId == model.StudentId &&
            m.AssessmentId == model.AssessmentId &&
            (!excludeMarkId.HasValue || m.Id != excludeMarkId.Value));

        if (duplicate)
        {
            ModelState.AddModelError(string.Empty,
                "Marks already exist for this student and assessment. Edit the existing record instead.");
        }

        return ModelState.IsValid ? assessment : null;
    }
}
