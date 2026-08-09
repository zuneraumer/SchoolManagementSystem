using System.Text.RegularExpressions;

namespace SchoolManagment.Services;

public static class TeacherUsernameHelper
{
    public static string SuggestFromEmployeeCode(string? employeeCode, string? firstName)
    {
        var fromCode = Sanitize(employeeCode);
        if (!string.IsNullOrEmpty(fromCode))
        {
            return fromCode;
        }

        var fromName = Sanitize(firstName);
        return string.IsNullOrEmpty(fromName) ? "teacher" : fromName;
    }

    public static string ToIdentityEmail(string userName) =>
        $"{Sanitize(userName)}@teachers.local";

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return Regex.Replace(value.Trim().ToLowerInvariant(), @"[^a-z0-9._-]", "");
    }
}
