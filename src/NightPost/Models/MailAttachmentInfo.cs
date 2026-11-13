using System;

namespace NightPost.Models;

/// <summary>
/// Metadata describing an email attachment that can be saved to disk.
/// </summary>
public sealed class MailAttachmentInfo
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MailAttachmentInfo"/> class.
    /// </summary>
    /// <param name="fileName">The sanitized attachment filename.</param>
    /// <param name="contentType">The MIME content type of the attachment.</param>
    /// <param name="sizeBytes">The size of the decoded attachment in bytes.</param>
    /// <param name="content">The decoded byte content of the attachment.</param>
    public MailAttachmentInfo(string fileName, string contentType, long sizeBytes, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(contentType);
        ArgumentNullException.ThrowIfNull(content);

        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Content = content;
    }

    /// <summary>
    /// Gets the attachment file name.
    /// </summary>
    public string FileName { get; }

    /// <summary>
    /// Gets the MIME content type of the attachment.
    /// </summary>
    public string ContentType { get; }

    /// <summary>
    /// Gets the decoded size in bytes.
    /// </summary>
    public long SizeBytes { get; }

    /// <summary>
    /// Gets the raw decoded bytes of the attachment.
    /// </summary>
    public byte[] Content { get; }
}
