using System;

namespace NightPost.Models;

/// <summary>
/// Summary of one mail folder (Inbox, Archive, Sent, Trash, ...) belonging to an account.
/// </summary>
public sealed class MailFolderInfo
{
    /// <summary>
    /// The key that identifies the Inbox (the Maildir root or primary spool).
    /// </summary>
    public const string INBOX_KEY = "INBOX";

    /// <summary>
    /// The key that identifies the Archive folder (~/mbox for mbox accounts).
    /// </summary>
    public const string ARCHIVE_KEY = "ARCHIVE";

    /// <summary>
    /// The key that identifies the Trash folder (~/.nightpost/trash.mbox or .Trash).
    /// </summary>
    public const string TRASH_KEY = "TRASH";

    /// <summary>
    /// Special key used in the folder picker list to trigger folder creation.
    /// </summary>
    public const string CREATE_NEW_KEY = "__CREATE_NEW__";

    /// <summary>
    /// Initializes a new instance of the <see cref="MailFolderInfo"/> class.
    /// </summary>
    /// <param name="key">The folder key: <see cref="INBOX_KEY"/> or a Maildir++ directory name such as ".Sent".</param>
    /// <param name="displayName">The human-readable name.</param>
    /// <param name="totalCount">Total number of messages.</param>
    /// <param name="unreadCount">Number of unread messages.</param>
    public MailFolderInfo(string key, string displayName, int totalCount, int unreadCount)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(displayName);

        Key = key;
        DisplayName = displayName;
        TotalCount = totalCount;
        UnreadCount = unreadCount;
    }

    /// <summary>
    /// Gets the folder key.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the human-readable folder name.
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// Gets the total number of messages in the folder.
    /// </summary>
    public int TotalCount { get; }

    /// <summary>
    /// Gets the number of unread messages in the folder.
    /// </summary>
    public int UnreadCount { get; }
}
