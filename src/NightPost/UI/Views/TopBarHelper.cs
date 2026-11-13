using System;
using NightPost.Models;

namespace NightPost.UI.Views;

/// <summary>
/// Shared helper for rendering the two-tone NightPost brand header bar across views.
/// </summary>
internal static class TopBarHelper
{
    private const string BrandPrefix = " ◈ NIGHT";
    private const string BrandSuffix = "POST";

    /// <summary>
    /// Writes the two-color NIGHTPOST title and context suffix on row 0 of the screen buffer.
    /// </summary>
    /// <param name="buffer">The target screen buffer.</param>
    /// <param name="theme">The active color theme.</param>
    /// <param name="contextSuffix">The view-specific suffix (e.g., folder and account).</param>
    /// <param name="maxWidth">Maximum visual columns available for the left title.</param>
    /// <returns>The total character length of the rendered left title.</returns>
    public static int WriteBrandTitle(
        AnsiScreenBuffer buffer,
        ColorTheme theme,
        string contextSuffix,
        int maxWidth)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(contextSuffix);

        int col = 0;

        buffer.WriteText(col, 0, BrandPrefix, theme.HeaderForeground, theme.HeaderBackground, bold: true, maxWidth: maxWidth);
        col += BrandPrefix.Length;

        if (col < maxWidth)
        {
            buffer.WriteText(col, 0, BrandSuffix, theme.UnreadForeground, theme.HeaderBackground, bold: true, maxWidth: maxWidth - col);
            col += BrandSuffix.Length;
        }

        if (col < maxWidth)
        {
            buffer.WriteText(col, 0, contextSuffix, theme.HeaderForeground, theme.HeaderBackground, bold: true, maxWidth: maxWidth - col);
        }

        return BrandPrefix.Length + BrandSuffix.Length + contextSuffix.Length;
    }
}
