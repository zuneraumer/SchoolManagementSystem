using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services.Email;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class EmailTemplatesController : Controller
{
    private readonly ApplicationDbContext _db;

    public EmailTemplatesController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var items = await _db.EmailTemplates.OrderBy(t => t.TemplateName).ToListAsync();
        return View(items);
    }

    public IActionResult Create() => View(new EmailTemplateFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EmailTemplateFormViewModel model)
    {
        model.Body = EmailTemplateRenderer.SanitizeHtml(model.Body);
        if (await _db.EmailTemplates.AnyAsync(t => t.TemplateKey == model.TemplateKey.Trim()))
        {
            ModelState.AddModelError(nameof(model.TemplateKey), "Template key must be unique.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        _db.EmailTemplates.Add(new EmailTemplate
        {
            TemplateKey = model.TemplateKey.Trim(),
            TemplateName = model.TemplateName.Trim(),
            Subject = model.Subject.Trim(),
            Body = model.Body,
            PlainTextBody = model.PlainTextBody,
            AvailableVariables = model.AvailableVariables,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Email template created.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var template = await _db.EmailTemplates.FindAsync(id);
        if (template is null) return NotFound();
        return View(Map(template));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EmailTemplateFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        model.Body = EmailTemplateRenderer.SanitizeHtml(model.Body);

        var duplicate = await _db.EmailTemplates.AnyAsync(t =>
            t.TemplateKey == model.TemplateKey.Trim() && t.Id != id);
        if (duplicate)
        {
            ModelState.AddModelError(nameof(model.TemplateKey), "Template key must be unique.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var template = await _db.EmailTemplates.FindAsync(id);
        if (template is null) return NotFound();

        template.TemplateKey = model.TemplateKey.Trim();
        template.TemplateName = model.TemplateName.Trim();
        template.Subject = model.Subject.Trim();
        template.Body = model.Body;
        template.PlainTextBody = model.PlainTextBody;
        template.AvailableVariables = model.AvailableVariables;
        template.IsActive = model.IsActive;
        template.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Email template updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var template = await _db.EmailTemplates.FindAsync(id);
        if (template is null) return NotFound();
        template.IsActive = !template.IsActive;
        template.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Success"] = template.IsActive ? "Template activated." : "Template deactivated.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Preview(int id)
    {
        var template = await _db.EmailTemplates.FindAsync(id);
        if (template is null) return NotFound();

        var sample = new Dictionary<string, string>
        {
            ["UserName"] = "jdoe",
            ["StudentName"] = "Jane Doe",
            ["ResetUrl"] = "https://example.com/Account/ResetPassword?token=sample",
            ["SchoolName"] = "School Management System",
            ["ExpirationMinutes"] = "45"
        };
        var rendered = EmailTemplateRenderer.Render(template.Subject, template.Body, template.PlainTextBody, sample);
        return View(new EmailTemplatePreviewViewModel
        {
            Id = template.Id,
            TemplateKey = template.TemplateKey,
            Subject = rendered.Subject,
            HtmlBody = rendered.HtmlBody,
            PlainTextBody = rendered.PlainTextBody,
            MissingVariables = rendered.MissingVariables
        });
    }

    private static EmailTemplateFormViewModel Map(EmailTemplate t) => new()
    {
        Id = t.Id,
        TemplateKey = t.TemplateKey,
        TemplateName = t.TemplateName,
        Subject = t.Subject,
        Body = t.Body,
        PlainTextBody = t.PlainTextBody,
        AvailableVariables = t.AvailableVariables,
        IsActive = t.IsActive
    };
}
