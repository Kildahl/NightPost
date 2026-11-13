using NightPost.Models;

namespace NightPost.Services;

/// <summary>
/// Sends outgoing emails via the local /usr/sbin/sendmail binary and saves a copy to .Sent.
/// </summary>
public interface ISendmailService
{
    /// <summary>
    /// Composes and dispatches an email via /usr/sbin/sendmail and records a sent copy in the account's Maildir.
    /// </summary>
    /// <param name="account">The sending mail account.</param>
    /// <param name="toAddresses">The recipient To address list.</param>
    /// <param name="ccAddresses">The optional recipient Cc address list.</param>
    /// <param name="subject">The email subject.</param>
    /// <param name="bodyText">The plain-text email body.</param>
    /// <param name="replyTarget">Optional parent message being replied to, used to populate In-Reply-To and References.</param>
    /// <param name="errorMessage">Outputs a descriptive error message if sending fails.</param>
    /// <returns>True if the email was sent successfully; otherwise false.</returns>
    bool SendEmail(
        MailAccount account,
        string toAddresses,
        string ccAddresses,
        string subject,
        string bodyText,
        MailItem? replyTarget,
        out string? errorMessage);
}
