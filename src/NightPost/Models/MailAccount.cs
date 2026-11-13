using System;

namespace NightPost.Models;

/// <summary>
/// Represents a local Maildir or mbox email account on the Linux system.
/// </summary>
public sealed class MailAccount
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MailAccount"/> class.
    /// </summary>
    /// <param name="emailAddress">The email address or account identifier (e.g., joi@wallace.com or root).</param>
    /// <param name="displayName">The human-readable sender name used when composing messages.</param>
    /// <param name="maildirPath">The absolute filesystem path to the root Maildir directory or mbox spool file.</param>
    /// <param name="isMbox">True if this account is a single-file mbox spool (such as /var/mail/mail); false for Maildir++.</param>
    /// <param name="userHome">The user's home directory path where ~/.nightpost, ~/mbox, etc. reside. If null, automatically resolved.</param>
    public MailAccount(string emailAddress, string displayName, string maildirPath, bool isMbox = false, string? userHome = null)
    {
        ArgumentNullException.ThrowIfNull(emailAddress);
        ArgumentNullException.ThrowIfNull(displayName);
        ArgumentNullException.ThrowIfNull(maildirPath);

        EmailAddress = emailAddress;
        DisplayName = displayName;
        MaildirPath = maildirPath;
        IsMbox = isMbox;
        UserHome = userHome ?? ResolveUserHome(emailAddress);
    }

    /// <summary>
    /// Gets the home directory path associated with this user account (e.g., /root or /home/joi).
    /// </summary>
    public string UserHome { get; }

    /// <summary>
    /// Gets the email address or account name (e.g., joi@wallace.com or root).
    /// </summary>
    public string EmailAddress { get; }

    /// <summary>
    /// Gets the human-readable sender display name.
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// Gets the absolute filesystem path to the Maildir directory or mbox spool file.
    /// </summary>
    public string MaildirPath { get; }

    /// <summary>
    /// Gets a value indicating whether this mailbox uses the single-file mbox format rather than a Maildir directory.
    /// </summary>
    public bool IsMbox { get; }

    /// <summary>
    /// Formats the account as a standard RFC 5322 From header value.
    /// </summary>
    /// <returns>A formatted sender string such as "Joi &lt;joi@wallace.com&gt;".</returns>
    public string GetFormattedSender()
    {
        string addressPart = EmailAddress.Contains('@', StringComparison.Ordinal)
            ? EmailAddress
            : $"{EmailAddress}@{Environment.MachineName}";

        if (string.IsNullOrWhiteSpace(DisplayName) || string.Equals(DisplayName, EmailAddress, StringComparison.OrdinalIgnoreCase))
        {
            return addressPart;
        }

        return $"{DisplayName} <{addressPart}>";
    }

    /// <summary>
    /// Resolves the home directory for a given account name or email address.
    /// </summary>
    /// <param name="accountName">The account name (e.g. root or joi@wallace.com).</param>
    /// <returns>The resolved home directory path.</returns>
    public static string ResolveUserHome(string accountName)
    {
        string username = accountName.Contains('@', StringComparison.Ordinal)
            ? accountName.Split('@')[0]
            : accountName;

        if (string.Equals(username, Environment.UserName, StringComparison.OrdinalIgnoreCase))
        {
            string current = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(current))
            {
                return current;
            }
        }

        if (System.IO.File.Exists("/etc/passwd"))
        {
            try
            {
                foreach (string line in System.IO.File.ReadAllLines("/etc/passwd"))
                {
                    string[] parts = line.Split(':');
                    if (parts.Length >= 6 && string.Equals(parts[0], username, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(parts[5]))
                        {
                            return parts[5];
                        }
                    }
                }
            }
            catch
            {
                // Ignore read errors
            }
        }

        if (string.Equals(username, "root", StringComparison.OrdinalIgnoreCase))
        {
            return "/root";
        }

        string candidate = System.IO.Path.Combine("/home", username);
        if (System.IO.Directory.Exists(candidate))
        {
            return candidate;
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }
}
