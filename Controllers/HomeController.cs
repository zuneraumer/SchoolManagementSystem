using Microsoft.AspNetCore.Mvc;
using SchoolManagment.Models;
using System.Diagnostics;

namespace SchoolManagment.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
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
        }

        return RedirectToAction("Login", "Account");
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
