using System.Collections.Generic;

using NightPost.Models;

namespace NightPost.Configuration;

/// <summary>
/// Manages loading, listing, and switching configurable color themes.
/// </summary>
public interface IThemeManager
{
    /// <summary>
    /// Gets the currently active color theme.
    /// </summary>
    ColorTheme CurrentTheme { get; }

    /// <summary>
    /// Gets the filename key of the currently active color theme.
    /// </summary>
    string CurrentThemeKey { get; }

    /// <summary>
    /// Lists all available theme keys and their parsed <see cref="ColorTheme"/> instances.
    /// </summary>
    /// <returns>A dictionary mapping theme keys to <see cref="ColorTheme"/> objects.</returns>
    IReadOnlyDictionary<string, ColorTheme> GetAvailableThemes();

    /// <summary>
    /// Activates the theme with the specified key and persists the selection.
    /// </summary>
    /// <param name="themeKey">The filename stem of the theme (e.g., bladerunner2049).</param>
    /// <returns>True if the theme was found and activated; otherwise false.</returns>
    bool SetActiveTheme(string themeKey);
}
