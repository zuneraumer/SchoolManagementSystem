using System.Text.RegularExpressions;

namespace SchoolManagment.Services;

public static class StudentUsernameHelper
{
    public static string SuggestFromRollNumber(string? rollNumber, string? firstName)
    {
        var fromRoll = Sanitize(rollNumber);
        if (!string.IsNullOrEmpty(fromRoll))
        {
            return fromRoll;
        }

        var fromName = Sanitize(firstName);
        return string.IsNullOrEmpty(fromName) ? "student" : fromName;
    }

    public static string ToIdentityEmail(string userName, string? contactEmail = null)
    {
        // Always use a synthetic Identity email so optional contact email is not used for auth
        // and does not collide with admin emails under RequireUniqueEmail.
        _ = contactEmail;
        return $"{Sanitize(userName)}@students.local";
    }

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return Regex.Replace(value.Trim().ToLowerInvariant(), @"[^a-z0-9._-]", "");
    }
}
