using Microsoft.AspNetCore.Identity;
using SchoolManagment.Models;

namespace SchoolManagment.Middleware;

/// <summary>
/// Forces students/teachers with MustChangePassword to complete password change before other pages.
/// </summary>
public class ForcePasswordChangeMiddleware
{
    private readonly RequestDelegate _next;

    public ForcePasswordChangeMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, UserManager<ApplicationUser> userManager)
    {
        if (context.User.Identity?.IsAuthenticated == true && !IsExemptPath(context.Request.Path))
        {
            var user = await userManager.GetUserAsync(context.User);
            if (user?.MustChangePassword == true)
            {
                if (context.User.IsInRole("Student"))
                {
                    context.Response.Redirect("/Student/ChangePassword");
                    return;
                }

                if (context.User.IsInRole("Teacher"))
                {
                    context.Response.Redirect("/Teacher/ChangePassword");
                    return;
                }
            }
        }

        await _next(context);
    }

    private static bool IsExemptPath(PathString path)
    {
        return path.StartsWithSegments("/Student/ChangePassword")
            || path.StartsWithSegments("/Teacher/ChangePassword")
            || path.StartsWithSegments("/Account/Logout")
            || path.StartsWithSegments("/Account/AccessDenied")
            || path.StartsWithSegments("/Account/ForgotPassword")
            || path.StartsWithSegments("/Account/StudentForgotPassword")
            || path.StartsWithSegments("/Account/ResetPassword")
            || path.StartsWithSegments("/css")
            || path.StartsWithSegments("/js")
            || path.StartsWithSegments("/lib")
            || path.StartsWithSegments("/Identity");
    }
}
