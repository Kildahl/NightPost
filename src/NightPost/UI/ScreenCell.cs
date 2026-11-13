using System;
using System.Text;

namespace NightPost.UI;

/// <summary>
/// Represents a single character cell and its styling attributes in the terminal screen buffer.
/// </summary>
public struct ScreenCell : IEquatable<ScreenCell>
{
    /// <summary>
    /// Gets or sets the Unicode rune displayed in this cell.
    /// </summary>
    public Rune Rune { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this cell is a continuation column for a preceding 2-cell character.
    /// </summary>
    public bool IsContinuation { get; set; }

    /// <summary>
    /// Gets or sets the character displayed in this cell as a standard BMP char.
    /// </summary>
    public char Character
    {
        get => Rune.IsBmp ? (char)Rune.Value : ' ';
        set => Rune = new Rune(value);
    }

    /// <summary>
    /// Gets or sets the foreground hex color (#RRGGBB).
    /// </summary>
    public string ForegroundHex { get; set; }

    /// <summary>
    /// Gets or sets the background hex color (#RRGGBB).
    /// </summary>
    public string BackgroundHex { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the character is rendered in bold.
    /// </summary>
    public bool Bold { get; set; }

    /// <inheritdoc />
    public readonly bool Equals(ScreenCell other)
    {
        return Rune == other.Rune
            && IsContinuation == other.IsContinuation
            && Bold == other.Bold
            && string.Equals(ForegroundHex, other.ForegroundHex, StringComparison.Ordinal)
            && string.Equals(BackgroundHex, other.BackgroundHex, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public override readonly bool Equals(object? obj)
    {
        return obj is ScreenCell other && Equals(other);
    }

    /// <inheritdoc />
    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Rune, IsContinuation, ForegroundHex, BackgroundHex, Bold);
    }
}
