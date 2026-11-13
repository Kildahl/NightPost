using System;
using System.Globalization;
using System.Text;

namespace NightPost.UI;

/// <summary>
/// Provides helper methods for 24-bit TrueColor ANSI escape sequences and fixed-width text formatting.
/// </summary>
public static class ColorUtils
{
    /// <summary>
    /// Unicode code point ranges representing wide (2-column) characters matching East Asian Wide / Fullwidth and Emoji glyphs.
    /// </summary>
    private static readonly (int Start, int End)[] WIDE_RANGES =
    [
        (0x1100, 0x115F),
        (0x231A, 0x231B),
        (0x2329, 0x232A),
        (0x23E9, 0x23EC),
        (0x23F0, 0x23F0),
        (0x23F3, 0x23F3),
        (0x25FD, 0x25FE),
        (0x2614, 0x2615),
        (0x2630, 0x2637),
        (0x2648, 0x2653),
        (0x267F, 0x267F),
        (0x268A, 0x268F),
        (0x2693, 0x2693),
        (0x26A1, 0x26A1),
        (0x26AA, 0x26AB),
        (0x26BD, 0x26BE),
        (0x26C4, 0x26C5),
        (0x26CE, 0x26CE),
        (0x26D4, 0x26D4),
        (0x26EA, 0x26EA),
        (0x26F2, 0x26F3),
        (0x26F5, 0x26F5),
        (0x26FA, 0x26FA),
        (0x26FD, 0x26FD),
        (0x2705, 0x2705),
        (0x270A, 0x270B),
        (0x2728, 0x2728),
        (0x274C, 0x274C),
        (0x274E, 0x274E),
        (0x2753, 0x2755),
        (0x2757, 0x2757),
        (0x2795, 0x2797),
        (0x27B0, 0x27B0),
        (0x27BF, 0x27BF),
        (0x2B1B, 0x2B1C),
        (0x2B50, 0x2B50),
        (0x2B55, 0x2B55),
        (0x2E80, 0x2E99),
        (0x2E9B, 0x2EF3),
        (0x2F00, 0x2FD5),
        (0x2FF0, 0x3029),
        (0x302E, 0x303E),
        (0x3041, 0x3096),
        (0x309B, 0x30FF),
        (0x3105, 0x312F),
        (0x3131, 0x3163),
        (0x3165, 0x318E),
        (0x3190, 0x31E5),
        (0x31EF, 0x321E),
        (0x3220, 0xA48C),
        (0xA490, 0xA4C6),
        (0xA960, 0xA97C),
        (0xAC00, 0xD7A3),
        (0xF900, 0xFA6D),
        (0xFA70, 0xFAD9),
        (0xFE10, 0xFE19),
        (0xFE30, 0xFE52),
        (0xFE54, 0xFE66),
        (0xFE68, 0xFE6B),
        (0xFF01, 0xFF60),
        (0xFFE0, 0xFFE6),
        (0x16FE0, 0x16FE3),
        (0x16FF0, 0x16FF1),
        (0x17000, 0x187F7),
        (0x18800, 0x18CD5),
        (0x18CFF, 0x18D08),
        (0x1AFF0, 0x1AFF3),
        (0x1AFF5, 0x1AFFB),
        (0x1AFFD, 0x1AFFE),
        (0x1B000, 0x1B122),
        (0x1B132, 0x1B132),
        (0x1B150, 0x1B152),
        (0x1B155, 0x1B155),
        (0x1B164, 0x1B167),
        (0x1B170, 0x1B2FB),
        (0x1D300, 0x1D356),
        (0x1D360, 0x1D376),
        (0x1F004, 0x1F004),
        (0x1F0CF, 0x1F0CF),
        (0x1F18E, 0x1F18E),
        (0x1F191, 0x1F19A),
        (0x1F200, 0x1F202),
        (0x1F210, 0x1F23B),
        (0x1F240, 0x1F248),
        (0x1F250, 0x1F251),
        (0x1F260, 0x1F265),
        (0x1F300, 0x1F320),
        (0x1F32D, 0x1F335),
        (0x1F337, 0x1F37C),
        (0x1F37E, 0x1F393),
        (0x1F3A0, 0x1F3CA),
        (0x1F3CF, 0x1F3D3),
        (0x1F3E0, 0x1F3F0),
        (0x1F3F4, 0x1F3F4),
        (0x1F3F8, 0x1F43E),
        (0x1F440, 0x1F440),
        (0x1F442, 0x1F4FC),
        (0x1F4FF, 0x1F53D),
        (0x1F54B, 0x1F54E),
        (0x1F550, 0x1F567),
        (0x1F57A, 0x1F57A),
        (0x1F595, 0x1F596),
        (0x1F5A4, 0x1F5A4),
        (0x1F5FB, 0x1F64F),
        (0x1F680, 0x1F6C5),
        (0x1F6CC, 0x1F6CC),
        (0x1F6D0, 0x1F6D2),
        (0x1F6D5, 0x1F6D7),
        (0x1F6DC, 0x1F6DF),
        (0x1F6EB, 0x1F6EC),
        (0x1F6F4, 0x1F6FC),
        (0x1F7E0, 0x1F7EB),
        (0x1F7F0, 0x1F7F0),
        (0x1F90C, 0x1F93A),
        (0x1F93C, 0x1F945),
        (0x1F947, 0x1F9FF),
        (0x1FA70, 0x1FA7C),
        (0x1FA80, 0x1FA89),
        (0x1FA8F, 0x1FAC6),
        (0x1FACE, 0x1FADC),
        (0x1FADF, 0x1FAE9),
        (0x1FAF0, 0x1FAF8),
        (0x20000, 0x2A6DF),
        (0x2A700, 0x2B739),
        (0x2B740, 0x2B81D),
        (0x2B820, 0x2CEA1),
        (0x2CEB0, 0x2EBE0),
        (0x2EBF0, 0x2EE5D),
        (0x2F800, 0x2FA1D),
        (0x30000, 0x3134A),
        (0x31350, 0x323AF),
    ];

    /// <summary>
    /// Converts a hexadecimal color string (#RRGGBB) into an ANSI 24-bit foreground escape sequence.
    /// </summary>
    /// <param name="hexColor">The #RRGGBB color string.</param>
    /// <returns>The ANSI foreground escape code.</returns>
    public static string ForegroundAnsi(string hexColor)
    {
        (byte r, byte g, byte b) = ParseHex(hexColor);
        return $"\x1b[38;2;{r};{g};{b}m";
    }

    /// <summary>
    /// Converts a hexadecimal color string (#RRGGBB) into an ANSI 24-bit background escape sequence.
    /// </summary>
    /// <param name="hexColor">The #RRGGBB color string.</param>
    /// <returns>The ANSI background escape code.</returns>
    public static string BackgroundAnsi(string hexColor)
    {
        (byte r, byte g, byte b) = ParseHex(hexColor);
        return $"\x1b[48;2;{r};{g};{b}m";
    }

    /// <summary>
    /// Parses a #RRGGBB hexadecimal string into its red, green, and blue byte components.
    /// </summary>
    /// <param name="hexColor">The hex string to parse.</param>
    /// <returns>A tuple of (R, G, B) byte values.</returns>
    public static (byte R, byte G, byte B) ParseHex(string? hexColor)
    {
        if (string.IsNullOrWhiteSpace(hexColor))
        {
            return (200, 200, 200);
        }

        ReadOnlySpan<char> span = hexColor.AsSpan().Trim();
        if (span.StartsWith("#", StringComparison.Ordinal))
        {
            span = span.Slice(1);
        }

        if (span.Length == 6
            && byte.TryParse(span.Slice(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r)
            && byte.TryParse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g)
            && byte.TryParse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            return (r, g, b);
        }

        return (200, 200, 200);
    }

    /// <summary>
    /// Linearly blends two hex colors.
    /// </summary>
    /// <param name="fromHex">The starting color (#RRGGBB).</param>
    /// <param name="toHex">The target color (#RRGGBB).</param>
    /// <param name="amount">0 returns <paramref name="fromHex"/>, 1 returns <paramref name="toHex"/>.</param>
    /// <returns>The blended #RRGGBB color.</returns>
    public static string Blend(string fromHex, string toHex, double amount)
    {
        double t = Math.Clamp(amount, 0.0, 1.0);
        (byte r1, byte g1, byte b1) = ParseHex(fromHex);
        (byte r2, byte g2, byte b2) = ParseHex(toHex);

        int r = (int)Math.Round(r1 + ((r2 - r1) * t));
        int g = (int)Math.Round(g1 + ((g2 - g1) * t));
        int b = (int)Math.Round(b1 + ((b2 - b1) * t));
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    /// <summary>
    /// Calculates the visual width of a string in terminal cells, taking wide characters and emojis into account.
    /// </summary>
    /// <param name="text">The string to measure.</param>
    /// <returns>The total visual column width.</returns>
    public static int GetVisualWidth(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        int width = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            width += GetRuneWidth(rune);
        }

        return width;
    }

    /// <summary>
    /// Calculates the visual width of an individual Unicode rune in terminal cells.
    /// </summary>
    /// <param name="rune">The Unicode rune to evaluate.</param>
    /// <returns>0 for zero-width/control characters, 2 for wide characters/emojis, 1 for standard single-column characters.</returns>
    public static int GetRuneWidth(Rune rune)
    {
        int value = rune.Value;

        // Control characters
        if (value < 0x20 || (value >= 0x7F && value < 0xA0))
        {
            return 0;
        }

        // Fast path for standard ASCII printable characters
        if (value < 0x7F)
        {
            return 1;
        }

        // Non-spacing marks, enclosing marks, format controls (e.g. zero-width space, variation selectors)
        UnicodeCategory category = Rune.GetUnicodeCategory(rune);
        if (category is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.EnclosingMark
            or UnicodeCategory.Format
            or UnicodeCategory.Control)
        {
            return 0;
        }

        if (IsWideRune(value))
        {
            return 2;
        }

        return 1;
    }

    /// <summary>
    /// Performs a binary search against <see cref="WIDE_RANGES"/> to determine if a code point renders in two terminal columns.
    /// </summary>
    /// <param name="value">The Unicode scalar value.</param>
    /// <returns>True if the rune renders in two columns; otherwise false.</returns>
    public static bool IsWideRune(int value)
    {
        if (value < 0x1100)
        {
            return false;
        }

        int low = 0;
        int high = WIDE_RANGES.Length - 1;

        while (low <= high)
        {
            int mid = low + ((high - low) / 2);
            (int start, int end) = WIDE_RANGES[mid];

            if (value >= start && value <= end)
            {
                return true;
            }

            if (value < start)
            {
                high = mid - 1;
            }
            else
            {
                low = mid + 1;
            }
        }

        return false;
    }

    /// <summary>
    /// Truncates a string with an ellipsis if it exceeds the specified maximum visual column width, and sanitizes control characters.
    /// </summary>
    /// <param name="text">The input string.</param>
    /// <param name="maxVisualWidth">The maximum visual width in terminal columns.</param>
    /// <returns>A sanitized string of visual column width at most <paramref name="maxVisualWidth"/>.</returns>
    public static string Truncate(string? text, int maxVisualWidth)
    {
        if (maxVisualWidth <= 0 || string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string sanitized = SanitizeSingleLine(text);
        int totalVisualWidth = GetVisualWidth(sanitized);
        if (totalVisualWidth <= maxVisualWidth)
        {
            return sanitized;
        }

        if (maxVisualWidth == 1)
        {
            return "…";
        }

        int targetWidth = maxVisualWidth - 1;
        int currentWidth = 0;
        var sb = new StringBuilder(sanitized.Length);
        Span<char> runeChars = stackalloc char[2];

        foreach (Rune rune in sanitized.EnumerateRunes())
        {
            int runeWidth = GetRuneWidth(rune);
            if (currentWidth + runeWidth > targetWidth)
            {
                break;
            }

            int written = rune.EncodeToUtf16(runeChars);
            sb.Append(runeChars.Slice(0, written));
            currentWidth += runeWidth;
        }

        sb.Append('…');
        return sb.ToString();
    }

    /// <summary>
    /// Replaces tabs and line breaks with spaces and drops control characters so text renders predictably in a fixed-cell terminal grid.
    /// Preserves full Unicode scalar values including surrogate pairs and emojis.
    /// </summary>
    /// <param name="text">The raw text to sanitize.</param>
    /// <returns>A single-line sanitized string.</returns>
    public static string SanitizeSingleLine(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(text.Length);
        Span<char> runeChars = stackalloc char[2];

        foreach (Rune rune in text.EnumerateRunes())
        {
            int val = rune.Value;
            if (val is '\r' or '\n' or '\t')
            {
                sb.Append(' ');
            }
            else if (val is >= 0x20 and not 0x7F and not (>= 0x80 and <= 0x9F))
            {
                int written = rune.EncodeToUtf16(runeChars);
                sb.Append(runeChars.Slice(0, written));
            }
        }

        return sb.ToString();
    }
}
