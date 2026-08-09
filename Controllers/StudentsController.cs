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
public class StudentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public StudentsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<IActionResult> Index(string? search, int? classId, string? status)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(),
            "Id",
            "Name",
            classId);
        ViewBag.Search = search;
        ViewBag.SelectedClassId = classId;
        ViewBag.Status = status;

        var query = _context.Students
            .Include(s => s.Class)
            .Include(s => s.StudentSubjects)
                .ThenInclude(ss => ss.Subject)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s =>
                s.FirstName.Contains(term) ||
                s.LastName.Contains(term) ||
                s.RollNumber.Contains(term) ||
                (s.Email != null && s.Email.Contains(term)) ||
                (s.UserName != null && s.UserName.Contains(term)));
        }

        if (classId.HasValue)
        {
            query = query.Where(s => s.ClassId == classId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(s => s.Status == status);
        }

        var students = await query
            .OrderBy(s => s.Class!.Name)
            .ThenBy(s => s.RollNumber)
            .ToListAsync();
        return View(students);
    }

    public async Task<IActionResult> Details(int id)
    {
        var student = await _context.Students
            .Include(s => s.Class)
            .Include(s => s.StudentSubjects)
                .ThenInclude(ss => ss.Subject)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (student is null)
        {
            return NotFound();
        }

        ApplicationUser? account = null;
        if (!string.IsNullOrEmpty(student.IdentityUserId))
        {
            account = await _userManager.FindByIdAsync(student.IdentityUserId);
        }

        ViewBag.MustChangePassword = account?.MustChangePassword;
        ViewBag.LastLoginAt = account?.LastLoginAt;
        return View(student);
    }

    public async Task<IActionResult> Create(int? classId)
    {
        var model = new StudentFormViewModel
        {
            ClassId = classId ?? 0,
            AdmissionDate = DateTime.Today,
            Status = RecordStatus.Active,
            Gender = "Male",
            EnableLogin = false,
            MustChangePassword = true
        };
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentFormViewModel model)
    {
        await ValidateSubjectsBelongToClassAsync(model);
        await ValidateUniqueRegistrationAsync(model);
        await ValidateCredentialInputAsync(model, isCreate: true);

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var student = MapToEntity(model);
            student.RegisteredAt = DateTime.UtcNow;

            foreach (var subjectId in model.SelectedSubjectIds.Distinct())
            {
                student.StudentSubjects.Add(new StudentSubject { SubjectId = subjectId });
            }

            _context.Students.Add(student);
            await _context.SaveChangesAsync();

            string? shownPassword = null;
            if (model.EnableLogin)
            {
                var (ok, passwordOnce, error) = await CreateLoginAccountAsync(student, model);
                if (!ok)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }
                    else
                    {
                        _context.Students.Remove(student);
                        await _context.SaveChangesAsync();
                    }

                    ModelState.AddModelError(string.Empty, error ?? "Could not create student login.");
                    await PopulateLookupsAsync(model);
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
                ? "Student registered and login credentials created."
                : "Student registered successfully.";

            if (shownPassword is not null)
            {
                TempData["CreatedUserName"] = student.UserName;
                TempData["CreatedTempPassword"] = shownPassword;
                TempData["PasswordWarning"] = "Copy the temporary password now. It cannot be viewed again.";
            }

            return RedirectToAction(nameof(Details), new { id = student.Id });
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
        var student = await _context.Students
            .Include(s => s.StudentSubjects)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (student is null)
        {
            return NotFound();
        }

        var model = MapToViewModel(student);
        await PopulateAccountFieldsAsync(model, student);
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StudentFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        await ValidateSubjectsBelongToClassAsync(model);
        await ValidateUniqueRegistrationAsync(model, excludeStudentId: id);
        await ValidateCredentialInputAsync(model, isCreate: false);

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        var student = await _context.Students
            .Include(s => s.StudentSubjects)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (student is null)
        {
            return NotFound();
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            ApplyViewModel(student, model);
            student.UpdatedAt = DateTime.UtcNow;

            _context.StudentSubjects.RemoveRange(student.StudentSubjects);
            foreach (var subjectId in model.SelectedSubjectIds.Distinct())
            {
                student.StudentSubjects.Add(new StudentSubject
                {
                    StudentId = student.Id,
                    SubjectId = subjectId
                });
            }

            string? shownPassword = null;
            var (ok, passwordOnce, error) = await SyncLoginAccountAsync(student, model);
            if (!ok)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                ModelState.AddModelError(string.Empty, error ?? "Could not update student login.");
                await PopulateLookupsAsync(model);
                return View(model);
            }

            shownPassword = passwordOnce;
            await _context.SaveChangesAsync();
            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }

            TempData["Success"] = "Student updated successfully.";
            if (shownPassword is not null)
            {
                TempData["CreatedUserName"] = student.UserName;
                TempData["CreatedTempPassword"] = shownPassword;
                TempData["PasswordWarning"] = "Copy the temporary password now. It cannot be viewed again.";
            }

            return RedirectToAction(nameof(Details), new { id = student.Id });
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

    public async Task<IActionResult> Delete(int id)
    {
        var student = await _context.Students
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (student is null)
        {
            return NotFound();
        }

        return View(student);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var student = await _context.Students.FindAsync(id);
        if (student is null)
        {
            return NotFound();
        }

        if (!string.IsNullOrEmpty(student.IdentityUserId))
        {
            var user = await _userManager.FindByIdAsync(student.IdentityUserId);
            if (user is not null)
            {
                await _userManager.DeleteAsync(user);
            }
        }

        _context.Students.Remove(student);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Student deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> GetSubjectsByClass(int classId)
    {
        var subjects = await _context.ClassSubjects
            .Where(cs => cs.ClassId == classId && cs.Subject!.Status == RecordStatus.Active)
            .Select(cs => cs.Subject!)
            .OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Name })
            .ToListAsync();
        return Json(subjects);
    }

    [HttpGet]
    public IActionResult SuggestUsername(string? rollNumber, string? firstName)
    {
        return Json(new { userName = StudentUsernameHelper.SuggestFromRollNumber(rollNumber, firstName) });
    }

    private async Task ValidateUniqueRegistrationAsync(StudentFormViewModel model, int? excludeStudentId = null)
    {
        var exists = await _context.Students.AnyAsync(s =>
            s.RollNumber == model.RollNumber.Trim() &&
            (!excludeStudentId.HasValue || s.Id != excludeStudentId.Value));

        if (exists)
        {
            ModelState.AddModelError(nameof(model.RollNumber), "Registration number must be unique.");
        }
    }

    private async Task ValidateCredentialInputAsync(StudentFormViewModel model, bool isCreate)
    {
        var needsNewPassword = model.EnableLogin && (
            isCreate ||
            !model.HasExistingLogin ||
            model.ResetPassword);

        if (!model.EnableLogin)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(model.UserName))
        {
            ModelState.AddModelError(nameof(model.UserName), "Username is required when login is enabled.");
            return;
        }

        var userName = model.UserName.Trim();
        var linkedId = await GetLinkedUserIdAsync(model.Id);

        var usernameOnStudent = await _context.Students.AnyAsync(s =>
            s.UserName == userName && s.Id != model.Id);
        if (usernameOnStudent)
        {
            ModelState.AddModelError(nameof(model.UserName), "Username is already taken.");
        }

        var identityUser = await _userManager.FindByNameAsync(userName);
        if (identityUser is not null && identityUser.Id != linkedId)
        {
            ModelState.AddModelError(nameof(model.UserName), "Username is already taken.");
        }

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

    private async Task<string?> GetLinkedUserIdAsync(int studentId)
    {
        if (studentId <= 0)
        {
            return null;
        }

        return await _context.Students
            .Where(s => s.Id == studentId)
            .Select(s => s.IdentityUserId)
            .FirstOrDefaultAsync();
    }

    private async Task<(bool Ok, string? PasswordOnce, string? Error)> CreateLoginAccountAsync(
        Student student,
        StudentFormViewModel model)
    {
        await EnsureStudentRoleAsync();

        var userName = model.UserName!.Trim();
        var password = model.TemporaryPassword!;
        var identityEmail = StudentUsernameHelper.ToIdentityEmail(userName, model.Email);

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
            MustChangePassword = true,
            IsEnabled = RecordStatus.IsActive(model.Status),
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return (false, null, string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        await _userManager.AddToRoleAsync(user, "Student");

        student.UserName = userName;
        student.IdentityUserId = user.Id;
        return (true, password, null);
    }

    private async Task<(bool Ok, string? PasswordOnce, string? Error)> SyncLoginAccountAsync(
        Student student,
        StudentFormViewModel model)
    {
        if (!model.EnableLogin)
        {
            // Keep existing account but can disable; do not delete on uncheck unless never had login.
            // Spec: allow creating credentials later. Unchecking EnableLogin on existing account disables it.
            if (!string.IsNullOrEmpty(student.IdentityUserId))
            {
                var user = await _userManager.FindByIdAsync(student.IdentityUserId);
                if (user is not null)
                {
                    user.IsEnabled = false;
                    user.UpdatedAt = DateTime.UtcNow;
                    await _userManager.UpdateAsync(user);
                }
            }

            return (true, null, null);
        }

        if (string.IsNullOrEmpty(student.IdentityUserId))
        {
            return await CreateLoginAccountAsync(student, model);
        }

        var existing = await _userManager.FindByIdAsync(student.IdentityUserId);
        if (existing is null)
        {
            student.IdentityUserId = null;
            return await CreateLoginAccountAsync(student, model);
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
            student.UserName = userName;
        }

        existing.IsEnabled = RecordStatus.IsActive(model.Status);
        existing.MustChangePassword = model.MustChangePassword || model.ResetPassword;
        existing.FullName = $"{model.FirstName.Trim()} {model.LastName.Trim()}";
        existing.Email = StudentUsernameHelper.ToIdentityEmail(userName, model.Email);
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

        student.UserName = userName;
        return (true, passwordOnce, null);
    }

    private async Task EnsureStudentRoleAsync()
    {
        if (!await _roleManager.RoleExistsAsync("Student"))
        {
            await _roleManager.CreateAsync(new IdentityRole("Student"));
        }
    }

    private async Task PopulateAccountFieldsAsync(StudentFormViewModel model, Student student)
    {
        model.HasExistingLogin = !string.IsNullOrEmpty(student.IdentityUserId);
        model.ExistingUserName = student.UserName;
        model.UserName = student.UserName;
        model.EnableLogin = model.HasExistingLogin;
        model.MustChangePassword = true;

        if (!string.IsNullOrEmpty(student.IdentityUserId))
        {
            var user = await _userManager.FindByIdAsync(student.IdentityUserId);
            if (user is not null)
            {
                model.ExistingMustChangePassword = user.MustChangePassword;
                model.MustChangePassword = user.MustChangePassword;
                model.LastLoginAt = user.LastLoginAt;
            }
        }
    }

    private async Task PopulateLookupsAsync(StudentFormViewModel model)
    {
        model.Classes = await _context.Classes
            .Where(c => c.Status == RecordStatus.Active || c.Id == model.ClassId)
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = string.IsNullOrEmpty(c.Section) ? c.Name : $"{c.Name} - {c.Section}",
                Selected = c.Id == model.ClassId
            })
            .ToListAsync();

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
                    Selected = model.SelectedSubjectIds.Contains(s.Id)
                })
                .ToListAsync();
        }
        else
        {
            model.Subjects = Enumerable.Empty<SelectListItem>();
        }
    }

    private async Task ValidateSubjectsBelongToClassAsync(StudentFormViewModel model)
    {
        if (model.SelectedSubjectIds.Count == 0)
        {
            return;
        }

        var validIds = await _context.ClassSubjects
            .Where(cs => cs.ClassId == model.ClassId)
            .Select(cs => cs.SubjectId)
            .ToListAsync();

        if (model.SelectedSubjectIds.Any(id => !validIds.Contains(id)))
        {
            ModelState.AddModelError(nameof(model.SelectedSubjectIds),
                "Selected subjects must belong to the chosen class.");
        }
    }

    private static Student MapToEntity(StudentFormViewModel model) => new()
    {
        FirstName = model.FirstName.Trim(),
        LastName = model.LastName.Trim(),
        RollNumber = model.RollNumber.Trim(),
        Gender = model.Gender,
        DateOfBirth = model.DateOfBirth,
        Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim(),
        Phone = model.Phone,
        Address = model.Address,
        GuardianName = model.GuardianName,
        GuardianPhone = model.GuardianPhone,
        ClassId = model.ClassId,
        AdmissionDate = model.AdmissionDate,
        Status = model.Status
    };

    private static StudentFormViewModel MapToViewModel(Student student) => new()
    {
        Id = student.Id,
        FirstName = student.FirstName,
        LastName = student.LastName,
        RollNumber = student.RollNumber,
        Gender = student.Gender,
        DateOfBirth = student.DateOfBirth,
        Email = student.Email,
        Phone = student.Phone,
        Address = student.Address,
        GuardianName = student.GuardianName,
        GuardianPhone = student.GuardianPhone,
        ClassId = student.ClassId,
        AdmissionDate = student.AdmissionDate,
        Status = student.Status,
        SelectedSubjectIds = student.StudentSubjects.Select(ss => ss.SubjectId).ToList()
    };

    private static void ApplyViewModel(Student student, StudentFormViewModel model)
    {
        student.FirstName = model.FirstName.Trim();
        student.LastName = model.LastName.Trim();
        student.RollNumber = model.RollNumber.Trim();
        student.Gender = model.Gender;
        student.DateOfBirth = model.DateOfBirth;
        student.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        student.Phone = model.Phone;
        student.Address = model.Address;
        student.GuardianName = model.GuardianName;
        student.GuardianPhone = model.GuardianPhone;
        student.ClassId = model.ClassId;
        student.AdmissionDate = model.AdmissionDate;
        student.Status = model.Status;
    }
}
