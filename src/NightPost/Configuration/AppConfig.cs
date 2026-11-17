using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace NightPost.Configuration;

/// <summary>
/// Represents the global configuration settings for NightPost.
/// </summary>
public sealed class AppConfig
{
    private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Gets or sets the filename stem of the currently active color theme.
    /// </summary>
    public string ActiveTheme { get; set; } = "bladerunner2049";

    /// <summary>
    /// Gets or sets the directory path containing JSON color scheme files.
    /// </summary>
    public string ThemesDirectory { get; set; } = "/etc/nightpost/themes";

    /// <summary>
    /// Gets or sets the optional account (e.g. "root" or "joi@wallace.com") opened on startup.
    /// When empty, the account is detected from the current Linux user or mail aliases.
    /// </summary>
    public string DefaultAccount { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the root directory containing virtual domain mailboxes.
    /// </summary>
    public string VhostsRootPath { get; set; } = "/var/mail/vhosts";

    /// <summary>
    /// Gets or sets the path to the local system mbox spool file for root (e.g. /var/mail/mail).
    /// </summary>
    public string RootMboxPath { get; set; } = "/var/mail/mail";

    /// <summary>
    /// Gets or sets the path to the system mail aliases file.
    /// </summary>
    public string AliasesFilePath { get; set; } = "/etc/aliases";

    /// <summary>
    /// Gets or sets the path to the system mailname file used to qualify bare local sender addresses (e.g. /etc/mailname).
    /// </summary>
    public string MailnameFilePath { get; set; } = "/etc/mailname";

    /// <summary>
    /// Gets or sets the path to the local sendmail binary.
    /// </summary>
    public string SendmailPath { get; set; } = "/usr/sbin/sendmail";

    /// <summary>
    /// Gets or sets the numeric Linux user ID for vmail ownership (-1 to auto-detect from /etc/passwd).
    /// </summary>
    public int VmailUid { get; set; } = -1;

    /// <summary>
    /// Gets or sets the numeric Linux group ID for vmail ownership (-1 to auto-detect from /etc/passwd).
    /// </summary>
    public int VmailGid { get; set; } = -1;

    /// <summary>
    /// Gets or sets the default directory when saving email attachments (empty defaults to the user's home directory).
    /// </summary>
    public string DefaultAttachmentsSaveDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the map of email addresses to human-readable display names.
    /// </summary>
    public Dictionary<string, string> DisplayNames { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["root"] = "root (System Spool)"
    };

    /// <summary>
    /// Loads the application configuration from the first available configuration path or returns default settings.
    /// </summary>
    /// <param name="loadedPath">Outputs the path from which configuration was loaded or will be saved.</param>
    /// <returns>The loaded or default <see cref="AppConfig"/> instance.</returns>
    public static AppConfig Load(out string loadedPath)
    {
        string homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string userConfigPath = !string.IsNullOrWhiteSpace(homeDir)
            ? Path.Combine(homeDir, ".config", "nightpost", "config.json")
            : string.Empty;

        var candidatePaths = new List<string>();
        if (!string.IsNullOrEmpty(userConfigPath))
        {
            candidatePaths.Add(userConfigPath);
        }

        candidatePaths.Add("/etc/nightpost/config.json");
        candidatePaths.Add(Path.Combine(AppContext.BaseDirectory, "config.json"));

        foreach (string path in candidatePaths)
        {
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    AppConfig? parsed = JsonSerializer.Deserialize<AppConfig>(json, SerializerOptions);
                    if (parsed is not null)
                    {
                        loadedPath = path;
                        return parsed;
                    }
                }
                catch (Exception)
                {
                    // Fall through to next candidate if file is unreadable or malformed.
                }
            }
        }

        loadedPath = !string.IsNullOrEmpty(userConfigPath)
            ? userConfigPath
            : "/etc/nightpost/config.json";
        return new AppConfig();
    }

    /// <summary>
    /// Persists the configuration to the specified file path.
    /// </summary>
    /// <param name="filePath">The destination JSON file path.</param>
    public void Save(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);

        try
        {
            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(this, SerializerOptions);
            File.WriteAllText(filePath, json);
        }
        catch (Exception)
        {
            // Ignore write errors on read-only filesystems.
        }
    }
}
