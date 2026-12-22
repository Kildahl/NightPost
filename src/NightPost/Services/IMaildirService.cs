using System.Collections.Generic;

using MimeKit;

using NightPost.Models;

namespace NightPost.Services;

/// <summary>
/// Provides direct filesystem operations for reading and modifying Dovecot Maildir++ mailboxes.
/// </summary>
public interface IMaildirService
{
    /// <summary>
    /// Loads all inbox messages (new/ and cur/) as well as sent messages (.Sent/) for thread correlation.
    /// </summary>
    /// <param name="account">The mail account whose Maildir should be read.</param>
    /// <param name="sentMessages">Outputs the list of sent messages from .Sent for thread correlation.</param>
    /// <returns>The list of inbox <see cref="MailItem"/> instances.</returns>
    IReadOnlyList<MailItem> LoadMailboxItems(MailAccount account, out IReadOnlyList<MailItem> sentMessages);

    /// <summary>
    /// Lists the folders available for an account (Inbox first, then Drafts, Sent, Junk, Trash, others).
    /// </summary>
    /// <param name="account">The account.</param>
    /// <returns>The folder summaries.</returns>
    IReadOnlyList<MailFolderInfo> ListFolders(MailAccount account);

    /// <summary>
    /// Loads all messages of a single folder.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="folderKey">A key from <see cref="MailFolderInfo.Key"/>.</param>
    /// <returns>The folder's messages.</returns>
    IReadOnlyList<MailItem> LoadFolderItems(MailAccount account, string folderKey);

    /// <summary>
    /// Creates a new folder for the specified account.
    /// </summary>
    /// <param name="account">The mail account.</param>
    /// <param name="folderName">The name for the new folder.</param>
    /// <param name="errorMessage">Outputs an error message if folder creation fails.</param>
    /// <returns>True if created successfully; otherwise false.</returns>
    bool CreateFolder(MailAccount account, string folderName, out string? errorMessage);

    /// <summary>
    /// Moves a mail item to the specified destination folder within the account.
    /// </summary>
    /// <param name="item">The mail item to move.</param>
    /// <param name="account">The owning mail account.</param>
    /// <param name="destinationFolderKey">The destination folder key.</param>
    /// <param name="errorMessage">Outputs an error message if the move fails.</param>
    /// <returns>True if moved successfully; otherwise false.</returns>
    bool MoveMail(MailItem item, MailAccount account, string destinationFolderKey, out string? errorMessage);

    /// <summary>
    /// Moves multiple mail items to the specified destination folder within the account.
    /// For mbox accounts, updates each source file once in descending index order to prevent index shifts.
    /// </summary>
    /// <param name="items">The mail items to move.</param>
    /// <param name="account">The owning mail account.</param>
    /// <param name="destinationFolderKey">The destination folder key.</param>
    /// <param name="errorMessage">Outputs the first error message encountered, if any.</param>
    /// <returns>The number of messages successfully moved.</returns>
    int MoveMails(IReadOnlyList<MailItem> items, MailAccount account, string destinationFolderKey, out string? errorMessage);

    /// <summary>
    /// Marks a message as read (Seen) by moving it to cur/ and ensuring the S flag is set.
    /// </summary>
    /// <param name="item">The mail item to mark as read.</param>
    /// <param name="account">The owning mail account.</param>
    void MarkAsRead(MailItem item, MailAccount account);

    /// <summary>
    /// Marks a message as unread (unseen) by removing the S flag (Maildir) or R status flag (mbox).
    /// </summary>
    /// <param name="item">The mail item to mark as unread.</param>
    /// <param name="account">The owning mail account.</param>
    void MarkAsUnread(MailItem item, MailAccount account);

    /// <summary>
    /// Marks multiple messages as read or unread in a single batch operation.
    /// For mbox accounts, updates each source file once to avoid redundant rewrites.
    /// </summary>
    /// <param name="items">The mail items to update.</param>
    /// <param name="account">The owning mail account.</param>
    /// <param name="isUnread">True to mark all targets unread; false to mark all read.</param>
    /// <param name="errorMessage">Outputs the first error message encountered, if any.</param>
    /// <returns>The number of messages updated.</returns>
    int MarkMultipleReadState(
        IReadOnlyList<MailItem> items,
        MailAccount account,
        bool isUnread,
        out string? errorMessage);

    /// <summary>
    /// Marks a message as replied by ensuring the R and S flags are set on its Maildir filename.
    /// </summary>
    /// <param name="item">The mail item that was replied to.</param>
    /// <param name="account">The owning mail account.</param>
    void MarkAsReplied(MailItem item, MailAccount account);

    /// <summary>
    /// Moves a message file to the account's .Trash/cur/ directory with :2,ST flags and proper vmail ownership.
    /// </summary>
    /// <param name="item">The mail item to move to Trash.</param>
    /// <param name="account">The owning mail account.</param>
    void MoveToTrash(MailItem item, MailAccount account);

    /// <summary>
    /// Moves multiple messages to Trash, or permanently deletes any that are already in Trash.
    /// For mbox accounts, updates each source file once in descending index order to prevent index shifts.
    /// </summary>
    /// <param name="items">The mail items to trash or permanently delete.</param>
    /// <param name="account">The owning mail account.</param>
    /// <param name="permanentlyDeletedCount">Outputs the number of messages permanently deleted from Trash.</param>
    /// <param name="errorMessage">Outputs the first error message encountered, if any.</param>
    /// <returns>The total number of messages trashed or permanently deleted.</returns>
    int MoveMultipleToTrash(
        IReadOnlyList<MailItem> items,
        MailAccount account,
        out int permanentlyDeletedCount,
        out string? errorMessage);

    /// <summary>
    /// Writes a copy of an outgoing RFC 5322 message into the account's .Sent/cur/ directory.
    /// </summary>
    /// <param name="message">The outgoing MIME message.</param>
    /// <param name="account">The sending mail account.</param>
    void SaveSentCopy(MimeMessage message, MailAccount account);
}
