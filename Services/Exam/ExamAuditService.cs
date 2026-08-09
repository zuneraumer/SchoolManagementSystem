using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Services.Exam;

public interface IExamAuditService
{
    Task LogAsync(
        string entityType,
        int entityId,
        string action,
        string? previousStatus,
        string newStatus,
        string? performedBy,
        string? comments = null,
        CancellationToken cancellationToken = default);
}

public class ExamAuditService : IExamAuditService
{
    private readonly ApplicationDbContext _db;

    public ExamAuditService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task LogAsync(
        string entityType,
        int entityId,
        string action,
        string? previousStatus,
        string newStatus,
        string? performedBy,
        string? comments = null,
        CancellationToken cancellationToken = default)
    {
        _db.ExamStatusHistories.Add(new ExamStatusHistory
        {
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            PerformedBy = performedBy,
            Comments = comments,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
    }
}
