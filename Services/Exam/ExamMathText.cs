using System.Net;
using System.Text.RegularExpressions;

namespace SchoolManagment.Services.Exam;

/// <summary>
/// Converts simple math notation in question text to HTML (superscript / subscript).
/// Supports \(7^2\), $7^2$, 7^{2}, 7^2, and matching subscript forms.
/// </summary>
public static partial class ExamMathText
{
    public static string ToHtml(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var encoded = WebUtility.HtmlEncode(text);

        // Delimited math: \( ... \) or $ ... $
        encoded = DelimitedMathRegex().Replace(encoded, m =>
        {
            var inner = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            return FormatInner(inner);
        });

        // Bare caret / underscore outside delimiters (e.g. 7^2)
        encoded = FormatInner(encoded);

        return encoded;
    }

    private static string FormatInner(string value)
    {
        value = value.Replace(@"^\circ", "°").Replace(@"\circ", "°");
        value = SupBraceRegex().Replace(value, "<sup>$1</sup>");
        value = SupSimpleRegex().Replace(value, "<sup>$1</sup>");
        value = SubBraceRegex().Replace(value, "<sub>$1</sub>");
        value = SubSimpleRegex().Replace(value, "<sub>$1</sub>");
        return value;
    }

    [GeneratedRegex(@"\\\((.+?)\\\)|\$([^$]+)\$", RegexOptions.Singleline)]
    private static partial Regex DelimitedMathRegex();

    [GeneratedRegex(@"\^\{([^}]+)\}")]
    private static partial Regex SupBraceRegex();

    [GeneratedRegex(@"\^([A-Za-z0-9]+)")]
    private static partial Regex SupSimpleRegex();

    [GeneratedRegex(@"_\{([^}]+)\}")]
    private static partial Regex SubBraceRegex();

    [GeneratedRegex(@"_([0-9]+)")]
    private static partial Regex SubSimpleRegex();
}
