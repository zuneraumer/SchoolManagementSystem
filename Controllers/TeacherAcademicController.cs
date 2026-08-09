using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Teacher")]
public class TeacherAcademicController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ITeacherContextService _teacherContext;
    private readonly ITeacherAuditService _audit;
    private readonly ITeacherFileStorage _files;

    public TeacherAcademicController(
        ApplicationDbContext db,
        ITeacherContextService teacherContext,
        ITeacherAuditService audit,
        ITeacherFileStorage files)
    {
        _db = db;
        _teacherContext = teacherContext;
        _audit = audit;
        _files = files;
    }

    // ---------- Lesson Plan ----------
    [HttpGet]
    public async Task<IActionResult> LessonPlan(TeacherScopedFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillScopedFilterAsync(teacher.Id, filter);

        var query = _db.LessonPlans.AsNoTracking()
            .Include(l => l.Class).Include(l => l.Subject)
            .Where(l => !l.IsDeleted && l.TeacherId == teacher.Id);
        query = ApplyScopedFilter(query, filter, l => l.AcademicYear, l => l.ClassId, l => l.Section, l => l.SubjectId, l => l.Status,
            l => l.Title.Contains(filter.Search!) || (l.Topic != null && l.Topic.Contains(filter.Search!)) || (l.Chapter != null && l.Chapter.Contains(filter.Search!)));

        filter.Page = Math.Max(1, filter.Page);
        filter.TotalCount = await query.CountAsync();
        var rows = await query.OrderByDescending(l => l.LessonDate)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(l => new LessonPlanListItemViewModel
            {
                Id = l.Id,
                LessonDate = l.LessonDate,
                ClassName = l.Class!.Name,
                Section = l.Section ?? l.Class.Section,
                SubjectName = l.Subject!.Name,
                Chapter = l.Chapter,
                Topic = l.Topic,
                Title = l.Title,
                Status = l.Status
            }).ToListAsync();

        ViewBag.Rows = rows;
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> LessonPlanCreate()
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var model = new LessonPlanFormViewModel { AcademicYear = TeacherPortalDefaults.CurrentAcademicYear() };
        await FillLessonFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LessonPlanCreate(LessonPlanFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillLessonFormAsync(teacher.Id, model);
            return View(model);
        }

        model.Section = await ResolveSectionAsync(model.ClassId, model.Section);
        var entity = MapLesson(model, teacher.Id, User.Identity?.Name);
        _db.LessonPlans.Add(entity);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "LessonPlanCreated", nameof(LessonPlan), entity.Id, entity.Title, User.Identity?.Name);
        TempData["Success"] = "Lesson plan created.";
        return RedirectToAction(nameof(LessonPlan));
    }

    [HttpGet]
    public async Task<IActionResult> LessonPlanEdit(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.LessonPlans.FirstOrDefaultAsync(l => l.Id == id && l.TeacherId == teacher.Id && !l.IsDeleted);
        if (entity is null) return NotFound();
        var model = MapLessonForm(entity);
        await FillLessonFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LessonPlanEdit(int id, LessonPlanFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (id != model.Id) return BadRequest();
        var entity = await _db.LessonPlans.FirstOrDefaultAsync(l => l.Id == id && l.TeacherId == teacher.Id && !l.IsDeleted);
        if (entity is null) return NotFound();
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillLessonFormAsync(teacher.Id, model);
            return View(model);
        }

        model.Section = await ResolveSectionAsync(model.ClassId, model.Section);
        ApplyLesson(entity, model, User.Identity?.Name);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "LessonPlanUpdated", nameof(LessonPlan), entity.Id, entity.Title, User.Identity?.Name);
        TempData["Success"] = "Lesson plan updated.";
        return RedirectToAction(nameof(LessonPlan));
    }

    [HttpGet]
    public async Task<IActionResult> LessonPlanDetails(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.LessonPlans.AsNoTracking().Include(l => l.Class).Include(l => l.Subject)
            .FirstOrDefaultAsync(l => l.Id == id && l.TeacherId == teacher.Id && !l.IsDeleted);
        return entity is null ? NotFound() : View(entity);
    }

    [HttpGet]
    public async Task<IActionResult> LessonPlanPrint(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.LessonPlans.AsNoTracking().Include(l => l.Class).Include(l => l.Subject)
            .FirstOrDefaultAsync(l => l.Id == id && l.TeacherId == teacher.Id && !l.IsDeleted);
        return entity is null ? NotFound() : View("LessonPlanDetails", entity);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LessonPlanDuplicate(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var src = await _db.LessonPlans.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id && l.TeacherId == teacher.Id && !l.IsDeleted);
        if (src is null) return NotFound();
        var copy = new LessonPlan
        {
            TeacherId = src.TeacherId,
            AcademicYear = src.AcademicYear,
            ClassId = src.ClassId,
            Section = src.Section,
            SubjectId = src.SubjectId,
            Title = src.Title + " (Copy)",
            Chapter = src.Chapter,
            Topic = src.Topic,
            LessonDate = src.LessonDate,
            Duration = src.Duration,
            LearningObjectives = src.LearningObjectives,
            TeachingMethod = src.TeachingMethod,
            ResourcesRequired = src.ResourcesRequired,
            LessonDescription = src.LessonDescription,
            Activities = src.Activities,
            HomeworkFollowUp = src.HomeworkFollowUp,
            TeacherRemarks = src.TeacherRemarks,
            Status = LessonPlanStatuses.Draft,
            CreatedBy = User.Identity?.Name,
            CreatedAt = DateTime.UtcNow
        };
        _db.LessonPlans.Add(copy);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Lesson plan duplicated.";
        return RedirectToAction(nameof(LessonPlanEdit), new { id = copy.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LessonPlanDelete(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.LessonPlans.FirstOrDefaultAsync(l => l.Id == id && l.TeacherId == teacher.Id && !l.IsDeleted);
        if (entity is null) return NotFound();
        entity.IsDeleted = true;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "LessonPlanDeleted", nameof(LessonPlan), id, entity.Title, User.Identity?.Name);
        TempData["Success"] = "Lesson plan deleted.";
        return RedirectToAction(nameof(LessonPlan));
    }

    // ---------- Homework ----------
    [HttpGet]
    public async Task<IActionResult> Homework(TeacherScopedFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillScopedFilterAsync(teacher.Id, filter);
        var query = _db.ClassHomeworks.AsNoTracking().Include(h => h.Class).Include(h => h.Subject)
            .Where(h => !h.IsDeleted && h.TeacherId == teacher.Id);
        query = ApplyScopedFilter(query, filter, h => h.AcademicYear, h => h.ClassId, h => h.Section, h => h.SubjectId, h => h.Status,
            h => h.Title.Contains(filter.Search!));
        filter.Page = Math.Max(1, filter.Page);
        filter.TotalCount = await query.CountAsync();
        ViewBag.Rows = await query.OrderByDescending(h => h.AssignedDate)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(h => new HomeworkListItemViewModel
            {
                Id = h.Id, Title = h.Title, ClassName = h.Class!.Name, Section = h.Section ?? h.Class.Section,
                SubjectName = h.Subject!.Name, AssignedDate = h.AssignedDate, DueDate = h.DueDate, Status = h.Status
            }).ToListAsync();
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> HomeworkCreate()
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var model = new HomeworkFormViewModel { AcademicYear = TeacherPortalDefaults.CurrentAcademicYear() };
        await FillHomeworkFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HomeworkCreate(HomeworkFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        ValidateDates(model.AssignedDate, model.DueDate, nameof(model.DueDate));
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillHomeworkFormAsync(teacher.Id, model);
            return View(model);
        }

        try
        {
            var saved = await _files.SaveAsync(model.Attachment, "homework");
            var entity = new ClassHomework
            {
                TeacherId = teacher.Id,
                AcademicYear = model.AcademicYear.Trim(),
                ClassId = model.ClassId,
                Section = await ResolveSectionAsync(model.ClassId, model.Section),
                SubjectId = model.SubjectId,
                Title = model.Title.Trim(),
                Description = model.Description,
                Instructions = model.Instructions,
                AssignedDate = model.AssignedDate.Date,
                DueDate = model.DueDate.Date,
                TotalMarks = model.TotalMarks,
                AttachmentPath = saved?.RelativePath,
                AttachmentOriginalName = saved?.OriginalName,
                Status = HomeworkStatuses.All.Contains(model.Status) ? model.Status : HomeworkStatuses.Draft,
                CreatedBy = User.Identity?.Name,
                CreatedAt = DateTime.UtcNow
            };
            _db.ClassHomeworks.Add(entity);
            await _db.SaveChangesAsync();
            await _audit.LogAsync(teacher.Id, "HomeworkCreated", nameof(ClassHomework), entity.Id, entity.Title, User.Identity?.Name);
            TempData["Success"] = "Homework created.";
            return RedirectToAction(nameof(Homework));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.Attachment), ex.Message);
            await FillHomeworkFormAsync(teacher.Id, model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> HomeworkEdit(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassHomeworks.FirstOrDefaultAsync(h => h.Id == id && h.TeacherId == teacher.Id && !h.IsDeleted);
        if (entity is null) return NotFound();
        var model = new HomeworkFormViewModel
        {
            Id = entity.Id, Title = entity.Title, AcademicYear = entity.AcademicYear, ClassId = entity.ClassId,
            Section = entity.Section, SubjectId = entity.SubjectId, Description = entity.Description,
            Instructions = entity.Instructions, AssignedDate = entity.AssignedDate, DueDate = entity.DueDate,
            TotalMarks = entity.TotalMarks, ExistingAttachmentPath = entity.AttachmentPath,
            ExistingAttachmentName = entity.AttachmentOriginalName, Status = entity.Status
        };
        await FillHomeworkFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HomeworkEdit(int id, HomeworkFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (id != model.Id) return BadRequest();
        var entity = await _db.ClassHomeworks.FirstOrDefaultAsync(h => h.Id == id && h.TeacherId == teacher.Id && !h.IsDeleted);
        if (entity is null) return NotFound();
        ValidateDates(model.AssignedDate, model.DueDate, nameof(model.DueDate));
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillHomeworkFormAsync(teacher.Id, model);
            return View(model);
        }

        try
        {
            var saved = await _files.SaveAsync(model.Attachment, "homework");
            if (saved is not null)
            {
                _files.DeleteIfExists(entity.AttachmentPath);
                entity.AttachmentPath = saved.Value.RelativePath;
                entity.AttachmentOriginalName = saved.Value.OriginalName;
            }

            entity.Title = model.Title.Trim();
            entity.AcademicYear = model.AcademicYear.Trim();
            entity.ClassId = model.ClassId;
            entity.Section = await ResolveSectionAsync(model.ClassId, model.Section);
            entity.SubjectId = model.SubjectId;
            entity.Description = model.Description;
            entity.Instructions = model.Instructions;
            entity.AssignedDate = model.AssignedDate.Date;
            entity.DueDate = model.DueDate.Date;
            entity.TotalMarks = model.TotalMarks;
            entity.Status = HomeworkStatuses.All.Contains(model.Status) ? model.Status : entity.Status;
            entity.ModifiedAt = DateTime.UtcNow;
            entity.ModifiedBy = User.Identity?.Name;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(teacher.Id, "HomeworkUpdated", nameof(ClassHomework), entity.Id, entity.Title, User.Identity?.Name);
            TempData["Success"] = "Homework updated.";
            return RedirectToAction(nameof(Homework));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.Attachment), ex.Message);
            await FillHomeworkFormAsync(teacher.Id, model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> HomeworkDetails(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassHomeworks.AsNoTracking().Include(h => h.Class).Include(h => h.Subject)
            .Include(h => h.Submissions).ThenInclude(s => s.Student)
            .FirstOrDefaultAsync(h => h.Id == id && h.TeacherId == teacher.Id && !h.IsDeleted);
        return entity is null ? NotFound() : View(entity);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HomeworkSetStatus(int id, string status)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassHomeworks.FirstOrDefaultAsync(h => h.Id == id && h.TeacherId == teacher.Id && !h.IsDeleted);
        if (entity is null) return NotFound();
        if (!HomeworkStatuses.All.Contains(status)) return BadRequest();
        entity.Status = status;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "HomeworkStatusChanged", nameof(ClassHomework), id, status, User.Identity?.Name);
        TempData["Success"] = $"Homework marked as {status}.";
        return RedirectToAction(nameof(HomeworkDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HomeworkDelete(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassHomeworks.FirstOrDefaultAsync(h => h.Id == id && h.TeacherId == teacher.Id && !h.IsDeleted);
        if (entity is null) return NotFound();
        entity.IsDeleted = true;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Homework deleted.";
        return RedirectToAction(nameof(Homework));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HomeworkDuplicate(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var src = await _db.ClassHomeworks.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id && h.TeacherId == teacher.Id && !h.IsDeleted);
        if (src is null) return NotFound();
        var copy = new ClassHomework
        {
            TeacherId = src.TeacherId,
            AcademicYear = src.AcademicYear,
            ClassId = src.ClassId,
            Section = src.Section,
            SubjectId = src.SubjectId,
            Title = src.Title + " (Copy)",
            Description = src.Description,
            Instructions = src.Instructions,
            AssignedDate = src.AssignedDate,
            DueDate = src.DueDate,
            TotalMarks = src.TotalMarks,
            AttachmentPath = src.AttachmentPath,
            AttachmentOriginalName = src.AttachmentOriginalName,
            Status = HomeworkStatuses.Draft,
            CreatedBy = User.Identity?.Name,
            CreatedAt = DateTime.UtcNow
        };
        _db.ClassHomeworks.Add(copy);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(HomeworkEdit), new { id = copy.Id });
    }

    // ---------- Assignments ----------
    [HttpGet]
    public async Task<IActionResult> Assignments(TeacherScopedFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillScopedFilterAsync(teacher.Id, filter);
        var query = _db.ClassAssignments.AsNoTracking().Include(a => a.Class).Include(a => a.Subject)
            .Where(a => !a.IsDeleted && a.TeacherId == teacher.Id);
        query = ApplyScopedFilter(query, filter, a => a.AcademicYear, a => a.ClassId, a => a.Section, a => a.SubjectId, a => a.Status,
            a => a.Title.Contains(filter.Search!));
        filter.Page = Math.Max(1, filter.Page);
        filter.TotalCount = await query.CountAsync();
        ViewBag.Rows = await query.OrderByDescending(a => a.AssignedDate)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(a => new AssignmentListItemViewModel
            {
                Id = a.Id, Title = a.Title, ClassName = a.Class!.Name, Section = a.Section ?? a.Class.Section,
                SubjectName = a.Subject!.Name, AssignedDate = a.AssignedDate, DueDate = a.DueDate,
                MaximumMarks = a.MaximumMarks, Status = a.Status
            }).ToListAsync();
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> AssignmentCreate()
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var model = new AssignmentFormViewModel { AcademicYear = TeacherPortalDefaults.CurrentAcademicYear() };
        await FillAssignmentFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignmentCreate(AssignmentFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        ValidateAssignmentModel(model);
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillAssignmentFormAsync(teacher.Id, model);
            return View(model);
        }

        try
        {
            var saved = await _files.SaveAsync(model.Attachment, "assignments");
            var entity = new ClassAssignment
            {
                TeacherId = teacher.Id,
                AcademicYear = model.AcademicYear.Trim(),
                ClassId = model.ClassId,
                Section = await ResolveSectionAsync(model.ClassId, model.Section),
                SubjectId = model.SubjectId,
                Title = model.Title.Trim(),
                Description = model.Description,
                Instructions = model.Instructions,
                AssignedDate = model.AssignedDate.Date,
                DueDate = model.DueDate.Date,
                MaximumMarks = model.MaximumMarks,
                PassingMarks = model.PassingMarks,
                AllowLateSubmission = model.AllowLateSubmission,
                AttachmentPath = saved?.RelativePath,
                AttachmentOriginalName = saved?.OriginalName,
                Status = ClassAssignmentStatuses.Draft,
                CreatedBy = User.Identity?.Name,
                CreatedAt = DateTime.UtcNow
            };
            _db.ClassAssignments.Add(entity);
            await _db.SaveChangesAsync();
            await EnsureAssignmentSubmissionRowsAsync(entity);
            await _audit.LogAsync(teacher.Id, "AssignmentCreated", nameof(ClassAssignment), entity.Id, entity.Title, User.Identity?.Name);
            TempData["Success"] = "Assignment created.";
            return RedirectToAction(nameof(Assignments));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.Attachment), ex.Message);
            await FillAssignmentFormAsync(teacher.Id, model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> AssignmentEdit(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassAssignments.FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacher.Id && !a.IsDeleted);
        if (entity is null) return NotFound();
        var model = new AssignmentFormViewModel
        {
            Id = entity.Id, Title = entity.Title, AcademicYear = entity.AcademicYear, ClassId = entity.ClassId,
            Section = entity.Section, SubjectId = entity.SubjectId, Description = entity.Description,
            Instructions = entity.Instructions, AssignedDate = entity.AssignedDate, DueDate = entity.DueDate,
            MaximumMarks = entity.MaximumMarks, PassingMarks = entity.PassingMarks,
            AllowLateSubmission = entity.AllowLateSubmission, ExistingAttachmentPath = entity.AttachmentPath,
            ExistingAttachmentName = entity.AttachmentOriginalName, Status = entity.Status
        };
        await FillAssignmentFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignmentEdit(int id, AssignmentFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (id != model.Id) return BadRequest();
        var entity = await _db.ClassAssignments.FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacher.Id && !a.IsDeleted);
        if (entity is null) return NotFound();
        ValidateAssignmentModel(model);
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillAssignmentFormAsync(teacher.Id, model);
            return View(model);
        }

        try
        {
            var saved = await _files.SaveAsync(model.Attachment, "assignments");
            if (saved is not null)
            {
                _files.DeleteIfExists(entity.AttachmentPath);
                entity.AttachmentPath = saved.Value.RelativePath;
                entity.AttachmentOriginalName = saved.Value.OriginalName;
            }

            entity.Title = model.Title.Trim();
            entity.AcademicYear = model.AcademicYear.Trim();
            entity.ClassId = model.ClassId;
            entity.Section = await ResolveSectionAsync(model.ClassId, model.Section);
            entity.SubjectId = model.SubjectId;
            entity.Description = model.Description;
            entity.Instructions = model.Instructions;
            entity.AssignedDate = model.AssignedDate.Date;
            entity.DueDate = model.DueDate.Date;
            entity.MaximumMarks = model.MaximumMarks;
            entity.PassingMarks = model.PassingMarks;
            entity.AllowLateSubmission = model.AllowLateSubmission;
            if (ClassAssignmentStatuses.All.Contains(model.Status)) entity.Status = model.Status;
            entity.ModifiedAt = DateTime.UtcNow;
            entity.ModifiedBy = User.Identity?.Name;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(teacher.Id, "AssignmentUpdated", nameof(ClassAssignment), entity.Id, entity.Title, User.Identity?.Name);
            TempData["Success"] = "Assignment updated.";
            return RedirectToAction(nameof(Assignments));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.Attachment), ex.Message);
            await FillAssignmentFormAsync(teacher.Id, model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> AssignmentDetails(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassAssignments.AsNoTracking().Include(a => a.Class).Include(a => a.Subject)
            .FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacher.Id && !a.IsDeleted);
        return entity is null ? NotFound() : View(entity);
    }

    [HttpGet]
    public async Task<IActionResult> AssignmentSubmissions(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassAssignments.Include(a => a.Submissions).ThenInclude(s => s.Student)
            .FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacher.Id && !a.IsDeleted);
        if (entity is null) return NotFound();
        await EnsureAssignmentSubmissionRowsAsync(entity);
        var model = new AssignmentSubmissionsViewModel
        {
            AssignmentId = entity.Id,
            Title = entity.Title,
            MaximumMarks = entity.MaximumMarks,
            Rows = entity.Submissions.OrderBy(s => s.Student!.RollNumber).Select(s => new AssignmentSubmissionRowViewModel
            {
                SubmissionId = s.Id,
                StudentId = s.StudentId,
                StudentName = s.Student!.FullName,
                RollNumber = s.Student.RollNumber,
                SubmittedDate = s.SubmittedDate,
                SubmissionStatus = s.SubmissionStatus,
                MarksObtained = s.MarksObtained,
                Remarks = s.Remarks,
                Feedback = s.Feedback,
                AttachmentPath = s.AttachmentPath
            }).ToList()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignmentSaveMarks(int assignmentId, List<AssignmentSubmissionRowViewModel> rows)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassAssignments.Include(a => a.Submissions)
            .FirstOrDefaultAsync(a => a.Id == assignmentId && a.TeacherId == teacher.Id && !a.IsDeleted);
        if (entity is null) return NotFound();

        foreach (var row in rows)
        {
            var sub = entity.Submissions.FirstOrDefault(s => s.Id == row.SubmissionId);
            if (sub is null) continue;
            if (row.MarksObtained.HasValue && row.MarksObtained.Value > entity.MaximumMarks)
            {
                TempData["Error"] = "Marks obtained cannot exceed maximum marks.";
                return RedirectToAction(nameof(AssignmentSubmissions), new { id = assignmentId });
            }

            sub.MarksObtained = row.MarksObtained;
            sub.Remarks = row.Remarks;
            sub.Feedback = row.Feedback;
            if (row.MarksObtained.HasValue)
            {
                sub.SubmissionStatus = "Evaluated";
                sub.SubmittedDate ??= DateTime.UtcNow;
            }
        }

        entity.Status = ClassAssignmentStatuses.Evaluated;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "AssignmentEvaluated", nameof(ClassAssignment), assignmentId, entity.Title, User.Identity?.Name);
        TempData["Success"] = "Marks and feedback saved.";
        return RedirectToAction(nameof(AssignmentSubmissions), new { id = assignmentId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignmentSetStatus(int id, string status)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassAssignments.FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacher.Id && !a.IsDeleted);
        if (entity is null) return NotFound();
        if (!ClassAssignmentStatuses.All.Contains(status)) return BadRequest();
        entity.Status = status;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "AssignmentStatusChanged", nameof(ClassAssignment), id, status, User.Identity?.Name);
        TempData["Success"] = $"Assignment status set to {status}.";
        return RedirectToAction(nameof(AssignmentDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignmentDelete(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.ClassAssignments.FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacher.Id && !a.IsDeleted);
        if (entity is null) return NotFound();
        entity.IsDeleted = true;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Assignment deleted.";
        return RedirectToAction(nameof(Assignments));
    }

    // ---------- Study Material ----------
    [HttpGet]
    public async Task<IActionResult> StudyMaterial(TeacherScopedFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillScopedFilterAsync(teacher.Id, filter);
        var query = _db.StudyMaterials.AsNoTracking().Include(m => m.Class).Include(m => m.Subject)
            .Where(m => !m.IsDeleted && m.TeacherId == teacher.Id);
        query = ApplyScopedFilter(query, filter, m => m.AcademicYear, m => m.ClassId, m => m.Section, m => m.SubjectId, m => m.Status,
            m => m.Title.Contains(filter.Search!) || (m.Topic != null && m.Topic.Contains(filter.Search!)));
        filter.Page = Math.Max(1, filter.Page);
        filter.TotalCount = await query.CountAsync();
        ViewBag.Rows = await query.OrderByDescending(m => m.PublishDate)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(m => new StudyMaterialListItemViewModel
            {
                Id = m.Id, Title = m.Title, MaterialType = m.MaterialType, ClassName = m.Class!.Name,
                Section = m.Section ?? m.Class.Section, SubjectName = m.Subject!.Name,
                PublishDate = m.PublishDate, Status = m.Status, FilePath = m.FilePath, ExternalLink = m.ExternalLink
            }).ToListAsync();
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> StudyMaterialCreate()
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var model = new StudyMaterialFormViewModel { AcademicYear = TeacherPortalDefaults.CurrentAcademicYear() };
        await FillStudyFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StudyMaterialCreate(StudyMaterialFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillStudyFormAsync(teacher.Id, model);
            return View(model);
        }

        try
        {
            var saved = await _files.SaveAsync(model.UploadFile, "materials");
            var entity = new StudyMaterial
            {
                TeacherId = teacher.Id,
                AcademicYear = model.AcademicYear.Trim(),
                ClassId = model.ClassId,
                Section = await ResolveSectionAsync(model.ClassId, model.Section),
                SubjectId = model.SubjectId,
                Title = model.Title.Trim(),
                MaterialType = StudyMaterialTypes.All.Contains(model.MaterialType) ? model.MaterialType : StudyMaterialTypes.Other,
                Description = model.Description,
                Chapter = model.Chapter,
                Topic = model.Topic,
                FilePath = saved?.RelativePath,
                FileOriginalName = saved?.OriginalName,
                ExternalLink = string.IsNullOrWhiteSpace(model.ExternalLink) ? null : model.ExternalLink.Trim(),
                PublishDate = model.PublishDate.Date,
                Status = StudyMaterialStatuses.All.Contains(model.Status) ? model.Status : StudyMaterialStatuses.Draft,
                CreatedBy = User.Identity?.Name,
                CreatedAt = DateTime.UtcNow
            };
            _db.StudyMaterials.Add(entity);
            await _db.SaveChangesAsync();
            await _audit.LogAsync(teacher.Id, "StudyMaterialUploaded", nameof(StudyMaterial), entity.Id, entity.Title, User.Identity?.Name);
            TempData["Success"] = "Study material saved.";
            return RedirectToAction(nameof(StudyMaterial));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.UploadFile), ex.Message);
            await FillStudyFormAsync(teacher.Id, model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> StudyMaterialEdit(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.StudyMaterials.FirstOrDefaultAsync(m => m.Id == id && m.TeacherId == teacher.Id && !m.IsDeleted);
        if (entity is null) return NotFound();
        var model = new StudyMaterialFormViewModel
        {
            Id = entity.Id, Title = entity.Title, AcademicYear = entity.AcademicYear, ClassId = entity.ClassId,
            Section = entity.Section, SubjectId = entity.SubjectId, MaterialType = entity.MaterialType,
            Description = entity.Description, Chapter = entity.Chapter, Topic = entity.Topic,
            ExistingFilePath = entity.FilePath, ExistingFileName = entity.FileOriginalName,
            ExternalLink = entity.ExternalLink, PublishDate = entity.PublishDate, Status = entity.Status
        };
        await FillStudyFormAsync(teacher.Id, model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StudyMaterialEdit(int id, StudyMaterialFormViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (id != model.Id) return BadRequest();
        var entity = await _db.StudyMaterials.FirstOrDefaultAsync(m => m.Id == id && m.TeacherId == teacher.Id && !m.IsDeleted);
        if (entity is null) return NotFound();
        if (!await ValidateScopedAsync(teacher.Id, model.ClassId, model.SubjectId, model))
        {
            await FillStudyFormAsync(teacher.Id, model);
            return View(model);
        }

        try
        {
            var saved = await _files.SaveAsync(model.UploadFile, "materials");
            if (saved is not null)
            {
                _files.DeleteIfExists(entity.FilePath);
                entity.FilePath = saved.Value.RelativePath;
                entity.FileOriginalName = saved.Value.OriginalName;
            }

            entity.Title = model.Title.Trim();
            entity.AcademicYear = model.AcademicYear.Trim();
            entity.ClassId = model.ClassId;
            entity.Section = await ResolveSectionAsync(model.ClassId, model.Section);
            entity.SubjectId = model.SubjectId;
            entity.MaterialType = StudyMaterialTypes.All.Contains(model.MaterialType) ? model.MaterialType : entity.MaterialType;
            entity.Description = model.Description;
            entity.Chapter = model.Chapter;
            entity.Topic = model.Topic;
            entity.ExternalLink = string.IsNullOrWhiteSpace(model.ExternalLink) ? null : model.ExternalLink.Trim();
            entity.PublishDate = model.PublishDate.Date;
            if (StudyMaterialStatuses.All.Contains(model.Status)) entity.Status = model.Status;
            entity.ModifiedAt = DateTime.UtcNow;
            entity.ModifiedBy = User.Identity?.Name;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(teacher.Id, "StudyMaterialUpdated", nameof(StudyMaterial), entity.Id, entity.Title, User.Identity?.Name);
            TempData["Success"] = "Study material updated.";
            return RedirectToAction(nameof(StudyMaterial));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.UploadFile), ex.Message);
            await FillStudyFormAsync(teacher.Id, model);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StudyMaterialSetStatus(int id, string status)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.StudyMaterials.FirstOrDefaultAsync(m => m.Id == id && m.TeacherId == teacher.Id && !m.IsDeleted);
        if (entity is null) return NotFound();
        if (!StudyMaterialStatuses.All.Contains(status)) return BadRequest();
        entity.Status = status;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "StudyMaterialStatusChanged", nameof(StudyMaterial), id, status, User.Identity?.Name);
        TempData["Success"] = $"Material status set to {status}.";
        return RedirectToAction(nameof(StudyMaterial));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StudyMaterialDelete(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var entity = await _db.StudyMaterials.FirstOrDefaultAsync(m => m.Id == id && m.TeacherId == teacher.Id && !m.IsDeleted);
        if (entity is null) return NotFound();
        entity.IsDeleted = true;
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = User.Identity?.Name;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id, "StudyMaterialDeleted", nameof(StudyMaterial), id, entity.Title, User.Identity?.Name);
        TempData["Success"] = "Study material deleted.";
        return RedirectToAction(nameof(StudyMaterial));
    }

    // ---------- Helpers ----------
    private async Task<Teacher?> RequireTeacherAsync() => await _teacherContext.GetCurrentTeacherAsync(User);

    private async Task FillScopedFilterAsync(int teacherId, TeacherScopedFilterViewModel filter)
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
        filter.PageSize = filter.PageSize is < 5 or > 100 ? 20 : filter.PageSize;
    }

    private static IQueryable<T> ApplyScopedFilter<T>(
        IQueryable<T> query,
        TeacherScopedFilterViewModel filter,
        System.Linq.Expressions.Expression<Func<T, string>> year,
        System.Linq.Expressions.Expression<Func<T, int>> classId,
        System.Linq.Expressions.Expression<Func<T, string?>> section,
        System.Linq.Expressions.Expression<Func<T, int>> subjectId,
        System.Linq.Expressions.Expression<Func<T, string>> status,
        System.Linq.Expressions.Expression<Func<T, bool>> searchPred)
    {
        if (!string.IsNullOrWhiteSpace(filter.AcademicYear))
            query = query.Where(Equal(year, filter.AcademicYear));
        if (filter.ClassId.HasValue)
            query = query.Where(Equal(classId, filter.ClassId.Value));
        if (!string.IsNullOrWhiteSpace(filter.Section))
            query = query.Where(Equal(section, filter.Section));
        if (filter.SubjectId.HasValue)
            query = query.Where(Equal(subjectId, filter.SubjectId.Value));
        if (!string.IsNullOrWhiteSpace(filter.Status))
            query = query.Where(Equal(status, filter.Status));
        if (!string.IsNullOrWhiteSpace(filter.Search))
            query = query.Where(searchPred);
        return query;
    }

    private static System.Linq.Expressions.Expression<Func<T, bool>> Equal<T, TVal>(
        System.Linq.Expressions.Expression<Func<T, TVal>> selector, TVal value)
    {
        var param = selector.Parameters[0];
        var body = System.Linq.Expressions.Expression.Equal(selector.Body, System.Linq.Expressions.Expression.Constant(value, typeof(TVal)));
        return System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(body, param);
    }

    private async Task<bool> ValidateScopedAsync(int teacherId, int classId, int subjectId, object model)
    {
        if (!ModelState.IsValid) return false;
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacherId, classId, subjectId))
        {
            ModelState.AddModelError(string.Empty, "You are not authorized to access this class/subject.");
            return false;
        }

        return true;
    }

    private void ValidateDates(DateTime assigned, DateTime due, string dueField)
    {
        if (due.Date < assigned.Date)
        {
            ModelState.AddModelError(dueField, "Due date cannot be earlier than assigned date.");
        }
    }

    private void ValidateAssignmentModel(AssignmentFormViewModel model)
    {
        ValidateDates(model.AssignedDate, model.DueDate, nameof(model.DueDate));
        if (model.MaximumMarks <= 0)
            ModelState.AddModelError(nameof(model.MaximumMarks), "Maximum marks must be greater than zero.");
        if (model.PassingMarks > model.MaximumMarks)
            ModelState.AddModelError(nameof(model.PassingMarks), "Passing marks cannot exceed maximum marks.");
    }

    private async Task<string?> ResolveSectionAsync(int classId, string? section)
    {
        if (!string.IsNullOrWhiteSpace(section)) return section.Trim();
        return await _db.Classes.AsNoTracking().Where(c => c.Id == classId).Select(c => c.Section).FirstOrDefaultAsync();
    }

    private async Task FillLessonFormAsync(int teacherId, LessonPlanFormViewModel model)
    {
        var filter = new TeacherScopedFilterViewModel();
        await FillScopedFilterAsync(teacherId, filter);
        model.AcademicYears = filter.AcademicYears;
        model.Classes = filter.Classes;
        model.Subjects = filter.Subjects;
        model.StatusOptions = LessonPlanStatuses.All.Select(s => new SelectListItem(s, s, s == model.Status)).ToList();
    }

    private async Task FillHomeworkFormAsync(int teacherId, HomeworkFormViewModel model)
    {
        var filter = new TeacherScopedFilterViewModel();
        await FillScopedFilterAsync(teacherId, filter);
        model.AcademicYears = filter.AcademicYears;
        model.Classes = filter.Classes;
        model.Subjects = filter.Subjects;
        model.StatusOptions = HomeworkStatuses.All.Select(s => new SelectListItem(s, s, s == model.Status)).ToList();
    }

    private async Task FillAssignmentFormAsync(int teacherId, AssignmentFormViewModel model)
    {
        var filter = new TeacherScopedFilterViewModel();
        await FillScopedFilterAsync(teacherId, filter);
        model.AcademicYears = filter.AcademicYears;
        model.Classes = filter.Classes;
        model.Subjects = filter.Subjects;
        model.StatusOptions = ClassAssignmentStatuses.All.Select(s => new SelectListItem(s, s, s == model.Status)).ToList();
    }

    private async Task FillStudyFormAsync(int teacherId, StudyMaterialFormViewModel model)
    {
        var filter = new TeacherScopedFilterViewModel();
        await FillScopedFilterAsync(teacherId, filter);
        model.AcademicYears = filter.AcademicYears;
        model.Classes = filter.Classes;
        model.Subjects = filter.Subjects;
        model.MaterialTypes = StudyMaterialTypes.All.Select(s => new SelectListItem(s, s, s == model.MaterialType)).ToList();
        model.StatusOptions = StudyMaterialStatuses.All.Select(s => new SelectListItem(s, s, s == model.Status)).ToList();
    }

    private static LessonPlan MapLesson(LessonPlanFormViewModel model, int teacherId, string? actor) => new()
    {
        TeacherId = teacherId,
        Title = model.Title.Trim(),
        AcademicYear = model.AcademicYear.Trim(),
        ClassId = model.ClassId,
        Section = model.Section,
        SubjectId = model.SubjectId,
        Chapter = model.Chapter,
        Topic = model.Topic,
        LessonDate = model.LessonDate.Date,
        Duration = model.Duration,
        LearningObjectives = model.LearningObjectives,
        TeachingMethod = model.TeachingMethod,
        ResourcesRequired = model.ResourcesRequired,
        LessonDescription = model.LessonDescription,
        Activities = model.Activities,
        HomeworkFollowUp = model.HomeworkFollowUp,
        TeacherRemarks = model.TeacherRemarks,
        Status = LessonPlanStatuses.All.Contains(model.Status) ? model.Status : LessonPlanStatuses.Draft,
        CreatedBy = actor,
        CreatedAt = DateTime.UtcNow
    };

    private static LessonPlanFormViewModel MapLessonForm(LessonPlan e) => new()
    {
        Id = e.Id, Title = e.Title, AcademicYear = e.AcademicYear, ClassId = e.ClassId, Section = e.Section,
        SubjectId = e.SubjectId, Chapter = e.Chapter, Topic = e.Topic, LessonDate = e.LessonDate,
        Duration = e.Duration, LearningObjectives = e.LearningObjectives, TeachingMethod = e.TeachingMethod,
        ResourcesRequired = e.ResourcesRequired, LessonDescription = e.LessonDescription, Activities = e.Activities,
        HomeworkFollowUp = e.HomeworkFollowUp, TeacherRemarks = e.TeacherRemarks, Status = e.Status
    };

    private static void ApplyLesson(LessonPlan e, LessonPlanFormViewModel model, string? actor)
    {
        e.Title = model.Title.Trim();
        e.AcademicYear = model.AcademicYear.Trim();
        e.ClassId = model.ClassId;
        e.Section = model.Section;
        e.SubjectId = model.SubjectId;
        e.Chapter = model.Chapter;
        e.Topic = model.Topic;
        e.LessonDate = model.LessonDate.Date;
        e.Duration = model.Duration;
        e.LearningObjectives = model.LearningObjectives;
        e.TeachingMethod = model.TeachingMethod;
        e.ResourcesRequired = model.ResourcesRequired;
        e.LessonDescription = model.LessonDescription;
        e.Activities = model.Activities;
        e.HomeworkFollowUp = model.HomeworkFollowUp;
        e.TeacherRemarks = model.TeacherRemarks;
        if (LessonPlanStatuses.All.Contains(model.Status)) e.Status = model.Status;
        e.ModifiedAt = DateTime.UtcNow;
        e.ModifiedBy = actor;
    }

    private async Task EnsureAssignmentSubmissionRowsAsync(ClassAssignment entity)
    {
        var studentIds = await _db.Students.AsNoTracking()
            .Where(s => s.ClassId == entity.ClassId && s.Status == RecordStatus.Active)
            .Select(s => s.Id).ToListAsync();
        var existing = entity.Submissions.Select(s => s.StudentId).ToHashSet();
        foreach (var studentId in studentIds.Where(id => !existing.Contains(id)))
        {
            entity.Submissions.Add(new AssignmentSubmission
            {
                AssignmentId = entity.Id,
                StudentId = studentId,
                SubmissionStatus = "Pending"
            });
        }

        if (entity.Id == 0) return;
        await _db.SaveChangesAsync();
    }
}
