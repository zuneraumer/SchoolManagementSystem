using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class TeachersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public TeachersController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<IActionResult> Index(string? search, string? status)
    {
        ViewBag.Search = search;
        ViewBag.Status = status;

        var query = _context.Teachers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.FirstName.Contains(term)
                || t.LastName.Contains(term)
                || t.EmployeeCode.Contains(term)
                || (t.Email != null && t.Email.Contains(term))
                || (t.UserName != null && t.UserName.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(t => t.Status == status);
        }

        var teachers = await query
            .OrderBy(t => t.EmployeeCode)
            .ToListAsync();
        return View(teachers);
    }

    public async Task<IActionResult> Details(int id)
    {
        var teacher = await _context.Teachers
            .Include(t => t.Assignments)
                .ThenInclude(a => a.Class)
            .Include(t => t.Assignments)
                .ThenInclude(a => a.Subject)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (teacher is null)
        {
            return NotFound();
        }

        ApplicationUser? account = null;
        if (!string.IsNullOrEmpty(teacher.IdentityUserId))
        {
            account = await _userManager.FindByIdAsync(teacher.IdentityUserId);
        }

        ViewBag.MustChangePassword = account?.MustChangePassword;
        ViewBag.LastLoginAt = account?.LastLoginAt;
        return View(teacher);
    }

    public IActionResult Create()
    {
        var model = new TeacherFormViewModel
        {
            JoiningDate = DateTime.Today,
            Status = RecordStatus.Active,
            Gender = "Male",
            EnableLogin = true,
            MustChangePassword = true
        };
        PopulateLookups(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TeacherFormViewModel model)
    {
        await ValidateUniqueEmployeeCodeAsync(model);
        await ValidateCredentialInputAsync(model, isCreate: true);

        if (!ModelState.IsValid)
        {
            PopulateLookups(model);
            return View(model);
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var teacher = MapToEntity(model);
            teacher.CreatedAt = DateTime.UtcNow;
            _context.Teachers.Add(teacher);
            await _context.SaveChangesAsync();

            string? shownPassword = null;
            if (model.EnableLogin)
            {
                var (ok, passwordOnce, error) = await CreateLoginAccountAsync(teacher, model);
                if (!ok)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }
                    else
                    {
                        _context.Teachers.Remove(teacher);
                        await _context.SaveChangesAsync();
                    }

                    ModelState.AddModelError(string.Empty, error ?? "Could not create teacher login.");
                    PopulateLookups(model);
                    return View(model);
                }

                shownPassword = passwordOnce;
                await _context.SaveChangesAsync();
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }

            TempData["Success"] = model.EnableLogin
                ? "Teacher registered and login credentials created."
                : "Teacher registered successfully.";

            if (shownPassword is not null)
            {
                TempData["CreatedUserName"] = teacher.UserName;
                TempData["CreatedTempPassword"] = shownPassword;
                TempData["PasswordWarning"] = "Copy the temporary password now. It cannot be viewed again.";
            }

            return RedirectToAction(nameof(Details), new { id = teacher.Id });
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }

            throw;
        }
    }

    public async Task<IActionResult> Edit(int id)
    {
        var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.Id == id);
        if (teacher is null)
        {
            return NotFound();
        }

        var model = MapToViewModel(teacher);
        await PopulateAccountFieldsAsync(model, teacher);
        PopulateLookups(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TeacherFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        await ValidateUniqueEmployeeCodeAsync(model, excludeTeacherId: id);
        await ValidateCredentialInputAsync(model, isCreate: false);

        if (!ModelState.IsValid)
        {
            PopulateLookups(model);
            return View(model);
        }

        var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.Id == id);
        if (teacher is null)
        {
            return NotFound();
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            ApplyViewModel(teacher, model);
            teacher.UpdatedAt = DateTime.UtcNow;

            var (ok, passwordOnce, error) = await SyncLoginAccountAsync(teacher, model);
            if (!ok)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                ModelState.AddModelError(string.Empty, error ?? "Could not update teacher login.");
                PopulateLookups(model);
                return View(model);
            }

            await _context.SaveChangesAsync();
            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }

            TempData["Success"] = "Teacher updated successfully.";
            if (passwordOnce is not null)
            {
                TempData["CreatedUserName"] = teacher.UserName;
                TempData["CreatedTempPassword"] = passwordOnce;
                TempData["PasswordWarning"] = "Copy the temporary password now. It cannot be viewed again.";
            }

            return RedirectToAction(nameof(Details), new { id = teacher.Id });
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }

            throw;
        }
    }

    public async Task<IActionResult> Assignments(int id)
    {
        var teacher = await _context.Teachers
            .Include(t => t.Assignments)
                .ThenInclude(a => a.Class)
            .Include(t => t.Assignments)
                .ThenInclude(a => a.Subject)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (teacher is null)
        {
            return NotFound();
        }

        var model = new TeacherAssignmentFormViewModel
        {
            TeacherId = teacher.Id,
            TeacherName = teacher.FullName,
            AcademicYear = $"{DateTime.Today.Year}-{DateTime.Today.Year + 1}"
        };
        await PopulateAssignmentLookupsAsync(model);
        ViewBag.Assignments = teacher.Assignments.OrderByDescending(a => a.CreatedAt).ToList();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assignments(TeacherAssignmentFormViewModel model)
    {
        var teacher = await _context.Teachers
            .Include(t => t.Assignments)
                .ThenInclude(a => a.Class)
            .Include(t => t.Assignments)
                .ThenInclude(a => a.Subject)
            .FirstOrDefaultAsync(t => t.Id == model.TeacherId);
        if (teacher is null)
        {
            return NotFound();
        }

        model.TeacherName = teacher.FullName;
        var classSubjectExists = await _context.ClassSubjects
            .AnyAsync(cs => cs.ClassId == model.ClassId && cs.SubjectId == model.SubjectId);
        if (!classSubjectExists)
        {
            ModelState.AddModelError(string.Empty, "Selected subject is not linked to the selected class.");
        }

        var duplicate = await _context.TeacherClassSubjects.AnyAsync(a =>
            a.TeacherId == model.TeacherId
            && a.ClassId == model.ClassId
            && a.SubjectId == model.SubjectId
            && a.AcademicYear == model.AcademicYear.Trim());
        if (duplicate)
        {
            ModelState.AddModelError(string.Empty, "This assignment already exists for the academic year.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateAssignmentLookupsAsync(model);
            ViewBag.Assignments = teacher.Assignments.OrderByDescending(a => a.CreatedAt).ToList();
            return View(model);
        }

        _context.TeacherClassSubjects.Add(new TeacherClassSubject
        {
            TeacherId = model.TeacherId,
            ClassId = model.ClassId,
            SubjectId = model.SubjectId,
            AcademicYear = model.AcademicYear.Trim(),
            Room = string.IsNullOrWhiteSpace(model.Room) ? null : model.Room.Trim(),
            PeriodsPerWeek = model.PeriodsPerWeek,
            Status = RecordStatus.Active,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        TempData["Success"] = "Assignment added.";
        return RedirectToAction(nameof(Assignments), new { id = model.TeacherId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAssignment(int id, int teacherId)
    {
        var assignment = await _context.TeacherClassSubjects
            .FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacherId);
        if (assignment is null)
        {
            return NotFound();
        }

        _context.TeacherClassSubjects.Remove(assignment);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Assignment removed.";
        return RedirectToAction(nameof(Assignments), new { id = teacherId });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.Id == id);
        if (teacher is null)
        {
            return NotFound();
        }

        return View(teacher);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.Id == id);
        if (teacher is null)
        {
            return NotFound();
        }

        if (!string.IsNullOrEmpty(teacher.IdentityUserId))
        {
            var user = await _userManager.FindByIdAsync(teacher.IdentityUserId);
            if (user is not null)
            {
                await _userManager.DeleteAsync(user);
            }
        }

        _context.Teachers.Remove(teacher);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Teacher deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateUniqueEmployeeCodeAsync(TeacherFormViewModel model, int? excludeTeacherId = null)
    {
        var code = model.EmployeeCode.Trim();
        var exists = await _context.Teachers.AnyAsync(t =>
            t.EmployeeCode == code && (!excludeTeacherId.HasValue || t.Id != excludeTeacherId.Value));
        if (exists)
        {
            ModelState.AddModelError(nameof(model.EmployeeCode), "Employee code is already in use.");
        }
    }

    private async Task ValidateCredentialInputAsync(TeacherFormViewModel model, bool isCreate)
    {
        if (!model.EnableLogin)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(model.UserName))
        {
            model.UserName = TeacherUsernameHelper.SuggestFromEmployeeCode(model.EmployeeCode, model.FirstName);
        }

        var userName = model.UserName!.Trim();
        model.UserName = userName;

        var linkedUserId = await GetLinkedUserIdAsync(model.Id);
        var existingByName = await _userManager.FindByNameAsync(userName);
        if (existingByName is not null && existingByName.Id != linkedUserId)
        {
            ModelState.AddModelError(nameof(model.UserName), "Username is already taken.");
        }

        var needsNewPassword = isCreate || !model.HasExistingLogin || model.ResetPassword;
        if (needsNewPassword)
        {
            if (string.IsNullOrWhiteSpace(model.TemporaryPassword))
            {
                ModelState.AddModelError(nameof(model.TemporaryPassword),
                    model.HasExistingLogin
                        ? "Enter a temporary password to reset the account."
                        : "Temporary password is required.");
            }
            else if (model.TemporaryPassword != model.ConfirmTemporaryPassword)
            {
                ModelState.AddModelError(nameof(model.ConfirmTemporaryPassword), "Passwords do not match.");
            }
        }
    }

    private async Task<string?> GetLinkedUserIdAsync(int teacherId)
    {
        if (teacherId <= 0)
        {
            return null;
        }

        return await _context.Teachers
            .Where(t => t.Id == teacherId)
            .Select(t => t.IdentityUserId)
            .FirstOrDefaultAsync();
    }

    private async Task<(bool Ok, string? PasswordOnce, string? Error)> CreateLoginAccountAsync(
        Teacher teacher,
        TeacherFormViewModel model)
    {
        await EnsureTeacherRoleAsync();

        var userName = model.UserName!.Trim();
        var password = model.TemporaryPassword!;
        var identityEmail = TeacherUsernameHelper.ToIdentityEmail(userName);

        if (await _userManager.FindByNameAsync(userName) is not null)
        {
            return (false, null, "Username is already taken.");
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = identityEmail,
            FullName = $"{model.FirstName.Trim()} {model.LastName.Trim()}",
            EmailConfirmed = true,
            MustChangePassword = model.MustChangePassword,
            IsEnabled = RecordStatus.IsActive(model.Status),
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return (false, null, string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        await _userManager.AddToRoleAsync(user, "Teacher");
        teacher.UserName = userName;
        teacher.IdentityUserId = user.Id;
        return (true, password, null);
    }

    private async Task<(bool Ok, string? PasswordOnce, string? Error)> SyncLoginAccountAsync(
        Teacher teacher,
        TeacherFormViewModel model)
    {
        if (!model.EnableLogin)
        {
            if (!string.IsNullOrEmpty(teacher.IdentityUserId))
            {
                var user = await _userManager.FindByIdAsync(teacher.IdentityUserId);
                if (user is not null)
                {
                    user.IsEnabled = false;
                    user.UpdatedAt = DateTime.UtcNow;
                    await _userManager.UpdateAsync(user);
                }
            }

            return (true, null, null);
        }

        if (string.IsNullOrEmpty(teacher.IdentityUserId))
        {
            return await CreateLoginAccountAsync(teacher, model);
        }

        var existing = await _userManager.FindByIdAsync(teacher.IdentityUserId);
        if (existing is null)
        {
            teacher.IdentityUserId = null;
            return await CreateLoginAccountAsync(teacher, model);
        }

        var userName = model.UserName!.Trim();
        if (!string.Equals(existing.UserName, userName, StringComparison.OrdinalIgnoreCase))
        {
            var taken = await _userManager.FindByNameAsync(userName);
            if (taken is not null && taken.Id != existing.Id)
            {
                return (false, null, "Username is already taken.");
            }

            existing.UserName = userName;
            existing.NormalizedUserName = _userManager.NormalizeName(userName);
            teacher.UserName = userName;
        }

        existing.IsEnabled = RecordStatus.IsActive(model.Status);
        existing.MustChangePassword = model.MustChangePassword || model.ResetPassword;
        existing.FullName = $"{model.FirstName.Trim()} {model.LastName.Trim()}";
        existing.Email = TeacherUsernameHelper.ToIdentityEmail(userName);
        existing.NormalizedEmail = _userManager.NormalizeEmail(existing.Email);
        existing.UpdatedAt = DateTime.UtcNow;

        string? passwordOnce = null;
        if (model.ResetPassword && !string.IsNullOrWhiteSpace(model.TemporaryPassword))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(existing);
            var reset = await _userManager.ResetPasswordAsync(existing, token, model.TemporaryPassword);
            if (!reset.Succeeded)
            {
                return (false, null, string.Join(" ", reset.Errors.Select(e => e.Description)));
            }

            existing.MustChangePassword = true;
            passwordOnce = model.TemporaryPassword;
        }

        var update = await _userManager.UpdateAsync(existing);
        if (!update.Succeeded)
        {
            return (false, null, string.Join(" ", update.Errors.Select(e => e.Description)));
        }

        teacher.UserName = userName;
        return (true, passwordOnce, null);
    }

    private async Task EnsureTeacherRoleAsync()
    {
        if (!await _roleManager.RoleExistsAsync("Teacher"))
        {
            await _roleManager.CreateAsync(new IdentityRole("Teacher"));
        }
    }

    private async Task PopulateAccountFieldsAsync(TeacherFormViewModel model, Teacher teacher)
    {
        model.HasExistingLogin = !string.IsNullOrEmpty(teacher.IdentityUserId);
        model.ExistingUserName = teacher.UserName;
        model.UserName = teacher.UserName;
        model.EnableLogin = model.HasExistingLogin;
        model.MustChangePassword = true;

        if (!string.IsNullOrEmpty(teacher.IdentityUserId))
        {
            var user = await _userManager.FindByIdAsync(teacher.IdentityUserId);
            if (user is not null)
            {
                model.MustChangePassword = user.MustChangePassword;
                model.LastLoginAt = user.LastLoginAt;
            }
        }
    }

    private void PopulateLookups(TeacherFormViewModel model)
    {
        model.StatusOptions = RecordStatus.All.Select(s => new SelectListItem
        {
            Value = s,
            Text = s,
            Selected = s == model.Status
        });
        model.GenderOptions = new[] { "Male", "Female", "Other" }.Select(g => new SelectListItem
        {
            Value = g,
            Text = g,
            Selected = g == model.Gender
        });
    }

    private async Task PopulateAssignmentLookupsAsync(TeacherAssignmentFormViewModel model)
    {
        model.Classes = await _context.Classes
            .Where(c => c.Status == RecordStatus.Active)
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = string.IsNullOrEmpty(c.Section) ? c.Name : $"{c.Name} - {c.Section}",
                Selected = c.Id == model.ClassId
            })
            .ToListAsync();

        model.Subjects = await _context.Subjects
            .Where(s => s.Status == RecordStatus.Active)
            .OrderBy(s => s.Name)
            .Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = s.Name,
                Selected = s.Id == model.SubjectId
            })
            .ToListAsync();
    }

    private static Teacher MapToEntity(TeacherFormViewModel model) => new()
    {
        EmployeeCode = model.EmployeeCode.Trim(),
        FirstName = model.FirstName.Trim(),
        LastName = model.LastName.Trim(),
        Gender = model.Gender,
        Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim(),
        Phone = model.Phone,
        Address = model.Address,
        Department = model.Department,
        Designation = model.Designation,
        JoiningDate = model.JoiningDate,
        Status = model.Status
    };

    private static TeacherFormViewModel MapToViewModel(Teacher teacher) => new()
    {
        Id = teacher.Id,
        EmployeeCode = teacher.EmployeeCode,
        FirstName = teacher.FirstName,
        LastName = teacher.LastName,
        Gender = teacher.Gender,
        Email = teacher.Email,
        Phone = teacher.Phone,
        Address = teacher.Address,
        Department = teacher.Department,
        Designation = teacher.Designation,
        JoiningDate = teacher.JoiningDate,
        Status = teacher.Status
    };

    private static void ApplyViewModel(Teacher teacher, TeacherFormViewModel model)
    {
        teacher.EmployeeCode = model.EmployeeCode.Trim();
        teacher.FirstName = model.FirstName.Trim();
        teacher.LastName = model.LastName.Trim();
        teacher.Gender = model.Gender;
        teacher.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        teacher.Phone = model.Phone;
        teacher.Address = model.Address;
        teacher.Department = model.Department;
        teacher.Designation = model.Designation;
        teacher.JoiningDate = model.JoiningDate;
        teacher.Status = model.Status;
    }
}
