using System;
using System.Net;
using System.Text.RegularExpressions;

namespace NightPost.Services;

/// <summary>
/// Converts HTML email bodies into clean, readable plain text for terminal display.
/// </summary>
public static class HtmlTextConverter
{
    private static readonly Regex HeadOrScriptRegex = new Regex(
        @"<(head|script|style)\b[^>]*>.*?</\1>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex CommentRegex = new Regex(
        @"<!--.*?-->",
        RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex ListItemRegex = new Regex(
        @"<li\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LineBreakTagRegex = new Regex(
        @"<(br|hr)\b[^>]*/?>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BlockTagRegex = new Regex(
        @"</?(p|div|tr|table|section|article|header|footer|blockquote|h[1-6]|ul|ol)\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LinkTagRegex = new Regex(
        @"<a\b[^>]*href\s*=\s*[""']([^""']+)[""'][^>]*>(.*?)</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex RemainingTagsRegex = new Regex(
        @"<[^>]+>",
        RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex MultipleBlankLinesRegex = new Regex(
        @"(\r?\n\s*){3,}",
        RegexOptions.Compiled);

    /// <summary>
    /// Converts an HTML string into formatted plain text while preserving paragraphs, lists, and hyperlink targets.
    /// </summary>
    /// <param name="html">The raw HTML content from an email part.</param>
    /// <returns>A readable plain-text representation of the HTML.</returns>
    public static string ConvertToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        string working = HeadOrScriptRegex.Replace(html, string.Empty);
        working = CommentRegex.Replace(working, string.Empty);

        working = LinkTagRegex.Replace(working, match =>
        {
            string href = match.Groups[1].Value.Trim();
            string inner = RemainingTagsRegex.Replace(match.Groups[2].Value, string.Empty).Trim();
            if (string.IsNullOrEmpty(inner) || string.Equals(inner, href, StringComparison.OrdinalIgnoreCase))
            {
                return href;
            }

            if (href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            {
                return inner;
            }

            return $"{inner} ({href})";
        });

        working = ListItemRegex.Replace(working, "\n  • ");
        working = LineBreakTagRegex.Replace(working, "\n");
        working = BlockTagRegex.Replace(working, "\n");
        working = RemainingTagsRegex.Replace(working, string.Empty);
        working = WebUtility.HtmlDecode(working);
        working = working.Replace("\r\n", "\n").Replace('\r', '\n');
        working = MultipleBlankLinesRegex.Replace(working, "\n\n");

        return working.Trim();
    }
}
