namespace NightPost.Models;

/// <summary>
/// Represents a 24-bit RGB hexadecimal color theme for the NightPost terminal user interface.
/// </summary>
public sealed class ColorTheme
{
    /// <summary>
    /// Gets or sets the display name of the color theme.
    /// </summary>
    public string Name { get; set; } = "Blade Runner 2049";

    /// <summary>
    /// Gets or sets the main application background hex color (#RRGGBB).
    /// </summary>
    public string Background { get; set; } = "#0B0E14";

    /// <summary>
    /// Gets or sets the header panel background hex color (#RRGGBB).
    /// </summary>
    public string HeaderBackground { get; set; } = "#121824";

    /// <summary>
    /// Gets or sets the header panel foreground hex color (#RRGGBB).
    /// </summary>
    public string HeaderForeground { get; set; } = "#00E5FF";

    /// <summary>
    /// Gets or sets the border and divider hex color (#RRGGBB).
    /// </summary>
    public string BorderColor { get; set; } = "#1F3A52";

    /// <summary>
    /// Gets or sets the highlighted selection background hex color (#RRGGBB).
    /// </summary>
    public string SelectionBackground { get; set; } = "#C85A17";

    /// <summary>
    /// Gets or sets the highlighted selection foreground hex color (#RRGGBB).
    /// </summary>
    public string SelectionForeground { get; set; } = "#FFF8E7";

    /// <summary>
    /// Gets or sets the foreground hex color for unread mail rows (#RRGGBB).
    /// </summary>
    public string UnreadForeground { get; set; } = "#FFB300";

    /// <summary>
    /// Gets or sets the foreground hex color for read mail rows (#RRGGBB).
    /// </summary>
    public string ReadForeground { get; set; } = "#94A3B8";

    /// <summary>
    /// Gets or sets the foreground hex color for thread tree connector lines (#RRGGBB).
    /// </summary>
    public string ThreadBranchColor { get; set; } = "#FF2A85";

    /// <summary>
    /// Gets or sets the accent hex color used for badges and keybinding hints (#RRGGBB).
    /// </summary>
    public string AccentColor { get; set; } = "#00E5FF";

    /// <summary>
    /// Gets or sets the bottom status bar background hex color (#RRGGBB).
    /// </summary>
    public string StatusBarBackground { get; set; } = "#151C28";

    /// <summary>
    /// Gets or sets the bottom status bar foreground hex color (#RRGGBB).
    /// </summary>
    public string StatusBarForeground { get; set; } = "#E2E8F0";

    /// <summary>
    /// Gets or sets the muted foreground hex color for secondary labels (#RRGGBB).
    /// </summary>
    public string MutedForeground { get; set; } = "#64748B";

    /// <summary>
    /// Gets or sets the text input field background hex color (#RRGGBB).
    /// </summary>
    public string InputBackground { get; set; } = "#141B26";

    /// <summary>
    /// Gets or sets the text input field foreground hex color (#RRGGBB).
    /// </summary>
    public string InputForeground { get; set; } = "#F8FAFC";
}
