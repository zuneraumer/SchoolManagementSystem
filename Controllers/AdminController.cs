using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;

    public AdminController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.ClassCount = await _context.Classes.CountAsync();
        ViewBag.SubjectCount = await _context.Subjects.CountAsync();
        ViewBag.StudentCount = await _context.Students.CountAsync();
        ViewBag.MarkCount = await _context.Marks.CountAsync();
        ViewBag.AssessmentCount = await _context.Assessments.CountAsync();
        return View();
    }
}
