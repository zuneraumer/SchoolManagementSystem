using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Services.Exam;

public interface IGradeService
{
    Task<string> GetGradeAsync(decimal percentage, CancellationToken cancellationToken = default);
    Task<GradeRule?> GetRuleAsync(decimal percentage, CancellationToken cancellationToken = default);
    decimal CalculatePercentage(decimal obtainedMarks, decimal maxMarks);
    decimal CalculateWeightedScore(decimal obtainedMarks, decimal maxMarks, decimal weightage);
}

public class GradeService : IGradeService
{
    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;

    public GradeService(ApplicationDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public decimal CalculatePercentage(decimal obtainedMarks, decimal maxMarks) =>
        GradeCalculator.CalculatePercentage(obtainedMarks, maxMarks);

    public decimal CalculateWeightedScore(decimal obtainedMarks, decimal maxMarks, decimal weightage)
    {
        if (maxMarks <= 0 || weightage <= 0)
        {
            return 0;
        }

        return Math.Round(obtainedMarks / maxMarks * weightage, 2);
    }

    public async Task<string> GetGradeAsync(decimal percentage, CancellationToken cancellationToken = default)
    {
        var rule = await GetRuleAsync(percentage, cancellationToken);
        return rule?.GradeName ?? GradeCalculator.CalculateGrade(percentage);
    }

    public async Task<GradeRule?> GetRuleAsync(decimal percentage, CancellationToken cancellationToken = default)
    {
        var rules = await _cache.GetOrCreateAsync("grade-rules-active", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await _db.GradeRules.AsNoTracking()
                .Where(g => g.IsActive)
                .OrderByDescending(g => g.MinPercentage)
                .ToListAsync(cancellationToken);
        });

        return rules?.FirstOrDefault(g => percentage >= g.MinPercentage && percentage <= g.MaxPercentage);
    }
}
