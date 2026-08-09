using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;

namespace SchoolManagment.Services.Email;

public interface ISmtpCredentialProtector
{
    string Encrypt(string plainPassword);
    string Decrypt(string encryptedPassword);
}

public class SmtpCredentialProtector : ISmtpCredentialProtector
{
    private readonly IDataProtector _protector;

    public SmtpCredentialProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("SchoolManagment.SmtpCredentials.v1");
    }

    public string Encrypt(string plainPassword) => _protector.Protect(plainPassword);

    public string Decrypt(string encryptedPassword) => _protector.Unprotect(encryptedPassword);
}

public static class TokenHashing
{
    public static string CreateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string Hash(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash);
    }
}

public class EmailRenderResult
{
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string? PlainTextBody { get; set; }
    public List<string> MissingVariables { get; set; } = new();
}

public static class EmailTemplateRenderer
{
    private static readonly Regex VariableRegex = new(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.Compiled);
    private static readonly Regex ScriptRegex = new(@"<script\b[^>]*>[\s\S]*?</script>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string SanitizeHtml(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        return ScriptRegex.Replace(html, string.Empty);
    }

    public static EmailRenderResult Render(
        string subject,
        string htmlBody,
        string? plainTextBody,
        IReadOnlyDictionary<string, string> variables,
        bool requireAllVariables = false)
    {
        var missing = new List<string>();
        CollectMissing(subject, variables, missing);
        CollectMissing(htmlBody, variables, missing);
        if (!string.IsNullOrEmpty(plainTextBody))
        {
            CollectMissing(plainTextBody, variables, missing);
        }

        if (requireAllVariables && missing.Count > 0)
        {
            throw new InvalidOperationException(
                "Missing template variables: " + string.Join(", ", missing.Distinct()));
        }

        return new EmailRenderResult
        {
            Subject = Replace(subject, variables),
            HtmlBody = SanitizeHtml(Replace(htmlBody, variables)),
            PlainTextBody = string.IsNullOrEmpty(plainTextBody) ? null : Replace(plainTextBody, variables),
            MissingVariables = missing.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    public static IReadOnlyList<string> ExtractVariables(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return Array.Empty<string>();
        }

        return VariableRegex.Matches(content)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(v => v)
            .ToList();
    }

    private static void CollectMissing(string content, IReadOnlyDictionary<string, string> variables, List<string> missing)
    {
        foreach (Match match in VariableRegex.Matches(content))
        {
            var key = match.Groups[1].Value;
            if (!variables.ContainsKey(key) && !variables.Keys.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)))
            {
                missing.Add(key);
            }
        }
    }

    private static string Replace(string content, IReadOnlyDictionary<string, string> variables)
    {
        return VariableRegex.Replace(content, match =>
        {
            var key = match.Groups[1].Value;
            var pair = variables.FirstOrDefault(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
            return pair.Key is null ? match.Value : pair.Value;
        });
    }
}
