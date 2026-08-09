using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Services;

public interface ITeacherContextService
{
    Task<Teacher?> GetCurrentTeacherAsync(System.Security.Claims.ClaimsPrincipal user);
    Task<List<TeacherClassSubject>> GetActiveAssignmentsAsync(int teacherId);
    IQueryable<Student> QueryAssignedStudents(int teacherId);
}

public class TeacherContextService : ITeacherContextService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TeacherContextService(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<Teacher?> GetCurrentTeacherAsync(System.Security.Claims.ClaimsPrincipal user)
    {
        var identityUser = await _userManager.GetUserAsync(user);
        if (identityUser is null)
        {
            return null;
        }

        return await _db.Teachers
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.IdentityUserId == identityUser.Id);
    }

    public async Task<List<TeacherClassSubject>> GetActiveAssignmentsAsync(int teacherId)
    {
        return await _db.TeacherClassSubjects
            .AsNoTracking()
            .Include(a => a.Class)
            .Include(a => a.Subject)
            .Where(a => a.TeacherId == teacherId && a.Status == RecordStatus.Active)
            .OrderBy(a => a.Class!.Name)
            .ThenBy(a => a.Subject!.Name)
            .ToListAsync();
    }

    public IQueryable<Student> QueryAssignedStudents(int teacherId)
    {
        var classIds = _db.TeacherClassSubjects
            .Where(a => a.TeacherId == teacherId && a.Status == RecordStatus.Active)
            .Select(a => a.ClassId)
            .Distinct();

        return _db.Students
            .AsNoTracking()
            .Include(s => s.Class)
            .Where(s => classIds.Contains(s.ClassId) && s.Status == RecordStatus.Active);
    }
}
