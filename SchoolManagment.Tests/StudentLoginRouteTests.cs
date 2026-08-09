using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Controllers;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Services.Email;
using Xunit;

namespace SchoolManagment.Tests;

public class StudentLoginRouteTests
{
    [Fact]
    public void StudentLogin_Get_RedirectsToUnifiedLogin()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var db = new ApplicationDbContext(options);
        var controller = new AccountController(
            userManager: null!,
            signInManager: null!,
            roleManager: null!,
            passwordResetService: new FakePasswordResetService(),
            db: db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        var result = controller.StudentLogin("/Student/Dashboard");
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Login", redirect.ActionName);
        Assert.Equal("/Student/Dashboard", redirect.RouteValues?["returnUrl"]);
    }

    [Fact]
    public void Login_Get_ReturnsUnifiedLoginView_WhenAnonymous()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var db = new ApplicationDbContext(options);
        var controller = new AccountController(
            userManager: null!,
            signInManager: null!,
            roleManager: null!,
            passwordResetService: new FakePasswordResetService(),
            db: db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        var result = controller.Login();
        var view = Assert.IsType<ViewResult>(result);
        Assert.IsType<SchoolManagment.Models.ViewModels.LoginViewModel>(view.Model);
    }

    private sealed class FakePasswordResetService : IPasswordResetService
    {
        public Task RequestResetAsync(string identifier, string accountRole, string resetBaseUrl, string? clientKey = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<(bool Ok, string? Error, ApplicationUser? User)> ValidateTokenAsync(string rawToken, CancellationToken cancellationToken = default)
            => Task.FromResult<(bool, string?, ApplicationUser?)>((false, "invalid", null));

        public Task<(bool Ok, string? Error)> ResetPasswordAsync(string rawToken, string newPassword, CancellationToken cancellationToken = default)
            => Task.FromResult<(bool, string?)>((false, "invalid"));
    }
}
