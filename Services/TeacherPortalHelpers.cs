using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Services;

public static class TeacherPortalDefaults
{
    public static string CurrentAcademicYear()
    {
        var year = DateTime.Today.Month >= 4 ? DateTime.Today.Year : DateTime.Today.Year - 1;
        return $"{year}-{year + 1}";
    }
}

public interface ITeacherAuditService
{
    Task LogAsync(int? teacherId, string action, string entityType, int? entityId, string? details, string? performedBy);
}

public class TeacherAuditService : ITeacherAuditService
{
    private readonly ApplicationDbContext _db;

    public TeacherAuditService(ApplicationDbContext db) => _db = db;

    public async Task LogAsync(int? teacherId, string action, string entityType, int? entityId, string? details, string? performedBy)
    {
        _db.TeacherAuditLogs.Add(new TeacherAuditLog
        {
            TeacherId = teacherId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            PerformedBy = performedBy,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }
}

public interface ITeacherFileStorage
{
    Task<(string RelativePath, string OriginalName)?> SaveAsync(IFormFile? file, string folder);
    bool DeleteIfExists(string? relativePath);
}

public class TeacherFileStorage : ITeacherFileStorage
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".jpg", ".jpeg", ".png"
    };

    private const long MaxBytes = 10 * 1024 * 1024;
    private readonly IWebHostEnvironment _env;

    public TeacherFileStorage(IWebHostEnvironment env) => _env = env;

    public async Task<(string RelativePath, string OriginalName)?> SaveAsync(IFormFile? file, string folder)
    {
        if (file is null || file.Length == 0)
        {
            return null;
        }

        if (file.Length > MaxBytes)
        {
            throw new InvalidOperationException("File size cannot exceed 10 MB.");
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            throw new InvalidOperationException("Unsupported file type. Allowed: PDF, DOC/DOCX, XLS/XLSX, PPT/PPTX, JPG, PNG.");
        }

        var relativeDir = Path.Combine("uploads", "teacher", folder);
        var physicalDir = Path.Combine(_env.WebRootPath, relativeDir);
        Directory.CreateDirectory(physicalDir);

        var storedName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var physicalPath = Path.Combine(physicalDir, storedName);
        await using (var stream = File.Create(physicalPath))
        {
            await file.CopyToAsync(stream);
        }

        var relativePath = "/" + Path.Combine(relativeDir, storedName).Replace('\\', '/');
        return (relativePath, Path.GetFileName(file.FileName));
    }

    public bool DeleteIfExists(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        var trimmed = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var physical = Path.Combine(_env.WebRootPath, trimmed);
        if (!File.Exists(physical))
        {
            return false;
        }

        File.Delete(physical);
        return true;
    }
}

public static class TeacherAuthorization
{
    public static async Task<bool> IsAssignedAsync(
        ApplicationDbContext db,
        int teacherId,
        int classId,
        int subjectId)
    {
        return await db.TeacherClassSubjects.AsNoTracking().AnyAsync(a =>
            a.TeacherId == teacherId
            && a.ClassId == classId
            && a.SubjectId == subjectId
            && a.Status == RecordStatus.Active);
    }

    public static string FormatClass(SchoolClass? c) =>
        c is null ? "-" : (string.IsNullOrEmpty(c.Section) ? c.Name : $"{c.Name} - {c.Section}");
}
