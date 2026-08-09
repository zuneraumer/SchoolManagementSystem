using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services.Email;

namespace SchoolManagment.Controllers;

public class AccountController : Controller
{
    private const string InvalidCredentialsMessage = "Invalid login credentials.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IPasswordResetService _passwordResetService;
    private readonly ApplicationDbContext _db;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        RoleManager<IdentityRole> roleManager,
        IPasswordResetService passwordResetService,
        ApplicationDbContext db)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;
        _passwordResetService = passwordResetService;
        _db = db;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAuthenticatedUser();
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAuthenticatedUser();
        }

        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await FindUserByIdentifierAsync(model.Identifier.Trim());
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, InvalidCredentialsMessage);
            return View(model);
        }

        var isAdmin = await _userManager.IsInRoleAsync(user, "Admin");
        var isStudent = await _userManager.IsInRoleAsync(user, "Student");
        var isTeacher = await _userManager.IsInRoleAsync(user, "Teacher");
        if (!isAdmin && !isStudent && !isTeacher)
        {
            ModelState.AddModelError(string.Empty, InvalidCredentialsMessage);
            return View(model);
        }

        if (isStudent)
        {
            var student = await _db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => s.IdentityUserId == user.Id);
            if (student is null || !RecordStatus.IsActive(student.Status))
            {
                ModelState.AddModelError(string.Empty, "Your account is inactive. Please contact the administrator.");
                return View(model);
            }
        }
        else if (isTeacher)
        {
            var teacher = await _db.Teachers.AsNoTracking()
                .FirstOrDefaultAsync(t => t.IdentityUserId == user.Id);
            if (teacher is null || !RecordStatus.IsActive(teacher.Status) || !user.IsEnabled)
            {
                ModelState.AddModelError(string.Empty, "Your teacher account is inactive. Please contact the administrator.");
                return View(model);
            }
        }
        else if (!user.IsEnabled)
        {
            ModelState.AddModelError(string.Empty, "This account is disabled. Contact an administrator.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user.UserName!, model.Password, model.RememberMe, lockoutOnFailure: false);

        if (!result.Succeeded)
        {
            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "This account is temporarily locked. Try again later.");
            }
            else
            {
                ModelState.AddModelError(string.Empty, InvalidCredentialsMessage);
            }

            return View(model);
        }

        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        if (isStudent && user.MustChangePassword)
        {
            return RedirectToAction("ChangePassword", "Student");
        }

        if (isTeacher && user.MustChangePassword)
        {
            return RedirectToAction("ChangePassword", "Teacher");
        }

        if (!string.IsNullOrEmpty(returnUrl)
            && Url.IsLocalUrl(returnUrl)
            && IsReturnUrlAllowedForRoles(returnUrl, isAdmin, isStudent, isTeacher))
        {
            return Redirect(returnUrl);
        }

        if (isAdmin)
        {
            return RedirectToAction("Index", "Admin");
        }

        if (isTeacher)
        {
            return RedirectToAction("Dashboard", "Teacher");
        }

        return RedirectToAction("Dashboard", "Student");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult StudentLogin(string? returnUrl = null)
    {
        return RedirectToAction(nameof(Login), new { returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public IActionResult StudentLogin(StudentLoginViewModel model, string? returnUrl = null)
    {
        return RedirectToAction(nameof(Login), new { returnUrl });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Signup()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAuthenticatedUser();
        }

        return View(new SignupViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Signup(SignupViewModel model)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAuthenticatedUser();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        const string adminRole = "Admin";
        if (!await _roleManager.RoleExistsAsync(adminRole))
        {
            await _roleManager.CreateAsync(new IdentityRole(adminRole));
        }

        var existing = await _userManager.FindByEmailAsync(model.Email);
        if (existing is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName,
            EmailConfirmed = true,
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, adminRole);
            await _signInManager.SignInAsync(user, isPersistent: false);
            return RedirectToAction("Index", "Admin");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction("Index", "Admin");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        return View(new UnifiedForgotPasswordViewModel { AccountType = "Admin" });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(UnifiedForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var accountType = model.AccountType == "Student" ? "Student" : "Admin";
        var resetUrl = Url.Action(nameof(ResetPassword), "Account", null, Request.Scheme)!;
        var clientKey = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _passwordResetService.RequestResetAsync(model.Identifier, accountType, resetUrl, clientKey);

        TempData["Success"] = "If an account exists, a password reset link has been sent.";
        return RedirectToAction(nameof(ForgotPassword));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult StudentForgotPassword()
    {
        return View(new StudentForgotPasswordViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StudentForgotPassword(StudentForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resetUrl = Url.Action(nameof(ResetPassword), "Account", null, Request.Scheme)!;
        var clientKey = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _passwordResetService.RequestResetAsync(model.UserName, "Student", resetUrl, clientKey);

        TempData["Success"] = "If an account exists, a password reset link has been sent.";
        return RedirectToAction(nameof(StudentForgotPassword));
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            TempData["Error"] = "Reset link is invalid.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        var (ok, error, _) = await _passwordResetService.ValidateTokenAsync(token);
        if (!ok)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(ForgotPassword));
        }

        return View(new ResetPasswordViewModel { Token = token });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (ok, error) = await _passwordResetService.ResetPasswordAsync(model.Token, model.NewPassword);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Unable to reset password.");
            return View(model);
        }

        TempData["Success"] = "Password reset successfully. You can sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    private async Task<ApplicationUser?> FindUserByIdentifierAsync(string identifier)
    {
        var byEmail = await _userManager.FindByEmailAsync(identifier);
        if (byEmail is not null)
        {
            return byEmail;
        }

        var byName = await _userManager.FindByNameAsync(identifier);
        if (byName is not null)
        {
            return byName;
        }

        var student = await _db.Students
            .AsNoTracking()
            .Where(s => s.RollNumber == identifier && s.IdentityUserId != null)
            .Select(s => new { s.IdentityUserId })
            .FirstOrDefaultAsync();

        if (student?.IdentityUserId is not null)
        {
            return await _userManager.FindByIdAsync(student.IdentityUserId);
        }

        var teacher = await _db.Teachers
            .AsNoTracking()
            .Where(t => (t.EmployeeCode == identifier || t.UserName == identifier) && t.IdentityUserId != null)
            .Select(t => new { t.IdentityUserId })
            .FirstOrDefaultAsync();

        if (teacher?.IdentityUserId is null)
        {
            return null;
        }

        return await _userManager.FindByIdAsync(teacher.IdentityUserId);
    }

    private IActionResult RedirectAuthenticatedUser()
    {
        if (User.IsInRole("Admin"))
        {
            return RedirectToAction("Index", "Admin");
        }

        if (User.IsInRole("Teacher"))
        {
            return RedirectToAction("Dashboard", "Teacher");
        }

        if (User.IsInRole("Student"))
        {
            return RedirectToAction("Dashboard", "Student");
        }

        return RedirectToAction("Index", "Home");
    }

    private static bool IsReturnUrlAllowedForRoles(string returnUrl, bool isAdmin, bool isStudent, bool isTeacher)
    {
        var path = returnUrl.Split('?', 2)[0];
        if (path.StartsWith("/Student", StringComparison.OrdinalIgnoreCase))
        {
            return isStudent;
        }

        if (path.StartsWith("/Teacher", StringComparison.OrdinalIgnoreCase))
        {
            return isTeacher;
        }

        if (isAdmin)
        {
            return !path.StartsWith("/Student", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWith("/Teacher", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
