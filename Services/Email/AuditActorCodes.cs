namespace SchoolManagment.Services.Email;

/// <summary>
/// Compact role codes stored in <c>EmailAuditLogs.ActorUserId</c> (not Identity GUIDs).
/// </summary>
public static class AuditActorCodes
{
    public const string Admin = "0";
    public const string Student = "1";

    public static string FromRole(string? role) =>
        string.Equals(role, "Student", StringComparison.OrdinalIgnoreCase) ? Student : Admin;
}
