using System;
using System.Collections.Generic;

namespace NightPost.Models;

/// <summary>
/// Represents an individual email message parsed from a Maildir file on disk.
/// </summary>
public sealed class MailItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MailItem"/> class.
    /// </summary>
    /// <param name="filePath">The full path to the Maildir file on disk.</param>
    /// <param name="messageId">The RFC 5322 Message-ID header value.</param>
    /// <param name="inReplyTo">The RFC 5322 In-Reply-To header value, if any.</param>
    /// <param name="references">The list of ancestor Message-IDs from the References header.</param>
    /// <param name="subject">The decoded email subject.</param>
    /// <param name="fromDisplay">The concise sender name or address for the inbox table.</param>
    /// <param name="fromFull">The full RFC 5322 From header string.</param>
    /// <param name="replyToAddress">The email address to use when replying to this message.</param>
    /// <param name="toFull">The full RFC 5322 To header string.</param>
    /// <param name="ccFull">The full RFC 5322 Cc header string.</param>
    /// <param name="date">The local date and time of the message.</param>
    /// <param name="isUnread">Whether the message is unread (in new/ or lacking the S flag).</param>
    /// <param name="isReplied">Whether the message has the R (Replied) flag.</param>
    /// <param name="isFromSentFolder">Whether the message originates from the .Sent folder.</param>
    /// <param name="bodyText">The readable plain-text body (or converted HTML fallback).</param>
    /// <param name="attachments">Any file attachments contained in the message.</param>
    public MailItem(
        string filePath,
        string messageId,
        string? inReplyTo,
        IReadOnlyList<string> references,
        string subject,
        string fromDisplay,
        string fromFull,
        string replyToAddress,
        string toFull,
        string ccFull,
        DateTimeOffset date,
        bool isUnread,
        bool isReplied,
        bool isFromSentFolder,
        string bodyText,
        IReadOnlyList<MailAttachmentInfo> attachments)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        ArgumentNullException.ThrowIfNull(messageId);
        ArgumentNullException.ThrowIfNull(references);
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(fromDisplay);
        ArgumentNullException.ThrowIfNull(fromFull);
        ArgumentNullException.ThrowIfNull(replyToAddress);
        ArgumentNullException.ThrowIfNull(toFull);
        ArgumentNullException.ThrowIfNull(ccFull);
        ArgumentNullException.ThrowIfNull(bodyText);
        ArgumentNullException.ThrowIfNull(attachments);

        FilePath = filePath;
        MessageId = messageId;
        InReplyTo = inReplyTo;
        References = references;
        Subject = subject;
        FromDisplay = fromDisplay;
        FromFull = fromFull;
        ReplyToAddress = replyToAddress;
        ToFull = toFull;
        CcFull = ccFull;
        Date = date;
        IsUnread = isUnread;
        IsReplied = isReplied;
        IsFromSentFolder = isFromSentFolder;
        BodyText = bodyText;
        Attachments = attachments;
    }

    /// <summary>
    /// Gets or sets the sequential 1-based numeric ID assigned in the inbox view.
    /// </summary>
    public int SequentialId { get; set; }

    /// <summary>
    /// Gets or sets the zero-based position of this message inside an mbox spool, or -1 for Maildir messages.
    /// </summary>
    public int MboxIndex { get; set; } = -1;

    /// <summary>
    /// Gets or sets the tree prefix string (such as "├─ " or "└─ ") used when rendering nested threads.
    /// </summary>
    public string ThreadPrefix { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the nesting depth within a thread (0 for root message).
    /// </summary>
    public int ThreadDepth { get; set; }

    /// <summary>
    /// Gets or sets the current filesystem path of the Maildir message file.
    /// </summary>
    public string FilePath { get; set; }

    /// <summary>
    /// Gets the normalized Message-ID of the email.
    /// </summary>
    public string MessageId { get; }

    /// <summary>
    /// Gets the normalized In-Reply-To Message-ID if present.
    /// </summary>
    public string? InReplyTo { get; }

    /// <summary>
    /// Gets the ordered list of ancestor Message-IDs from the References header.
    /// </summary>
    public IReadOnlyList<string> References { get; }

    /// <summary>
    /// Gets the email subject line.
    /// </summary>
    public string Subject { get; }

    /// <summary>
    /// Gets the short sender representation for the inbox list column.
    /// </summary>
    public string FromDisplay { get; }

    /// <summary>
    /// Gets the full sender string for the open mail header view.
    /// </summary>
    public string FromFull { get; }

    /// <summary>
    /// Gets the target email address for replies.
    /// </summary>
    public string ReplyToAddress { get; }

    /// <summary>
    /// Gets the full recipient header string.
    /// </summary>
    public string ToFull { get; }

    /// <summary>
    /// Gets the full CC header string.
    /// </summary>
    public string CcFull { get; }

    /// <summary>
    /// Gets the timestamp of the email.
    /// </summary>
    public DateTimeOffset Date { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the email is unread.
    /// </summary>
    public bool IsUnread { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the email has been replied to.
    /// </summary>
    public bool IsReplied { get; set; }

    /// <summary>
    /// Gets a value indicating whether this email was loaded from the .Sent folder to complete a thread.
    /// </summary>
    public bool IsFromSentFolder { get; }

    /// <summary>
    /// Gets the readable plain-text body of the email.
    /// </summary>
    public string BodyText { get; }

    /// <summary>
    /// Gets the list of attachments belonging to this email.
    /// </summary>
    public IReadOnlyList<MailAttachmentInfo> Attachments { get; }
}
