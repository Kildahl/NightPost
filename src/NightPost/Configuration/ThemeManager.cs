using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using NightPost.Models;

namespace NightPost.Configuration;

/// <summary>
/// Loads color schemes from JSON files on disk and provides fallback to the default Blade Runner 2049 theme.
/// </summary>
public sealed class ThemeManager : IThemeManager
{
    private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppConfig _config;
    private readonly string _configFilePath;
    private readonly Dictionary<string, ColorTheme> _themes = new Dictionary<string, ColorTheme>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemeManager"/> class.
    /// </summary>
    /// <param name="config">The application configuration.</param>
    /// <param name="configFilePath">The path where the configuration is saved.</param>
    public ThemeManager(AppConfig config, string configFilePath)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(configFilePath);

        _config = config;
        _configFilePath = configFilePath;

        ReloadThemes();

        if (_themes.TryGetValue(_config.ActiveTheme, out ColorTheme? configuredTheme))
        {
            CurrentThemeKey = _config.ActiveTheme;
            CurrentTheme = configuredTheme;
        }
        else if (_themes.TryGetValue("bladerunner2049", out ColorTheme? defaultTheme))
        {
            CurrentThemeKey = "bladerunner2049";
            CurrentTheme = defaultTheme;
        }
        else
        {
            CurrentThemeKey = "bladerunner2049";
            CurrentTheme = new ColorTheme();
            _themes[CurrentThemeKey] = CurrentTheme;
        }
    }

    /// <inheritdoc />
    public ColorTheme CurrentTheme { get; private set; }

    /// <inheritdoc />
    public string CurrentThemeKey { get; private set; }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, ColorTheme> GetAvailableThemes()
    {
        ReloadThemes();
        return _themes;
    }

    /// <inheritdoc />
    public bool SetActiveTheme(string themeKey)
    {
        ArgumentNullException.ThrowIfNull(themeKey);

        ReloadThemes();
        if (!_themes.TryGetValue(themeKey, out ColorTheme? selectedTheme))
        {
            return false;
        }

        CurrentThemeKey = themeKey;
        CurrentTheme = selectedTheme;
        _config.ActiveTheme = themeKey;
        _config.Save(_configFilePath);
        return true;
    }

    /// <summary>
    /// Scans known theme directories and populates the internal theme dictionary.
    /// </summary>
    private void ReloadThemes()
    {
        _themes.Clear();
        _themes["bladerunner2049"] = new ColorTheme();

        string homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidateDirs = new List<string>
        {
            _config.ThemesDirectory
        };

        if (!string.IsNullOrWhiteSpace(homeDir))
        {
            candidateDirs.Add(Path.Combine(homeDir, ".config", "nightpost", "themes"));
        }

        candidateDirs.Add("/etc/nightpost/themes");
        candidateDirs.Add("/usr/share/nightpost/themes");
        candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "themes"));

        foreach (string dir in candidateDirs)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            string[] files = Directory.GetFiles(dir, "*.json");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    ColorTheme? parsed = JsonSerializer.Deserialize<ColorTheme>(json, SerializerOptions);
                    if (parsed is not null)
                    {
                        string key = Path.GetFileNameWithoutExtension(file);
                        _themes[key] = parsed;
                    }
                }
                catch (Exception)
                {
                    // Skip invalid theme file.
                }
            }
        }
    }
}
