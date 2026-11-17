using System;
using System.Diagnostics;
using System.IO;
using System.Text;

using MimeKit;
using MimeKit.Utils;

using NightPost.Configuration;
using NightPost.Models;

namespace NightPost.Services;

/// <summary>
/// Implements local email delivery by piping RFC 5322 messages to /usr/sbin/sendmail and saving sent copies to .Sent/cur/.
/// </summary>
public sealed class SendmailService : ISendmailService
{
    private readonly AppConfig _config;
    private readonly IMaildirService _maildirService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendmailService"/> class.
    /// </summary>
    /// <param name="config">The application configuration.</param>
    /// <param name="maildirService">The Maildir service used to store sent copies and update reply flags.</param>
    public SendmailService(AppConfig config, IMaildirService maildirService)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(maildirService);

        _config = config;
        _maildirService = maildirService;
    }

    /// <inheritdoc />
    public bool SendEmail(
        MailAccount account,
        string toAddresses,
        string ccAddresses,
        string subject,
        string bodyText,
        MailItem? replyTarget,
        out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(toAddresses);
        ArgumentNullException.ThrowIfNull(ccAddresses);
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(bodyText);

        if (string.IsNullOrWhiteSpace(toAddresses))
        {
            errorMessage = "Recipient 'To' address is required.";
            return false;
        }

        try
        {
            var message = new MimeMessage();
            string senderAddress = account.EmailAddress.Contains('@', StringComparison.Ordinal)
                ? account.EmailAddress
                : $"{account.EmailAddress}@{ResolveSystemMailDomain()}";
            string senderName = account.IsMbox ? account.EmailAddress : account.DisplayName;
            message.From.Add(new MailboxAddress(senderName, senderAddress));

            InternetAddressList parsedTo = InternetAddressList.Parse(toAddresses);
            if (parsedTo.Count == 0)
            {
                errorMessage = "No valid recipient address in 'To' field.";
                return false;
            }

            message.To.AddRange(parsedTo);

            if (!string.IsNullOrWhiteSpace(ccAddresses))
            {
                InternetAddressList parsedCc = InternetAddressList.Parse(ccAddresses);
                message.Cc.AddRange(parsedCc);
            }

            message.Subject = string.IsNullOrWhiteSpace(subject) ? "(No Subject)" : subject.Trim();
            message.Date = DateTimeOffset.Now;

            string domain = senderAddress.Split('@')[1];
            message.MessageId = MimeUtils.GenerateMessageId(domain);

            if (replyTarget is not null && !string.IsNullOrWhiteSpace(replyTarget.MessageId))
            {
                message.InReplyTo = replyTarget.MessageId;
                foreach (string refId in replyTarget.References)
                {
                    message.References.Add(refId);
                }

                if (!message.References.Contains(replyTarget.MessageId))
                {
                    message.References.Add(replyTarget.MessageId);
                }
            }

            message.Body = new TextPart("plain")
            {
                Text = bodyText
            };

            if (!File.Exists(_config.SendmailPath))
            {
                errorMessage = $"Sendmail binary not found at {_config.SendmailPath}.";
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = _config.SendmailPath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add("-t");
            startInfo.ArgumentList.Add("-i");
            startInfo.ArgumentList.Add("-f");
            startInfo.ArgumentList.Add(senderAddress);

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                errorMessage = "Failed to start sendmail process.";
                return false;
            }

            using (Stream stdin = process.StandardInput.BaseStream)
            {
                message.WriteTo(stdin);
                stdin.Flush();
            }

            string stdErr = process.StandardError.ReadToEnd();
            process.WaitForExit(10000);

            if (process.ExitCode != 0)
            {
                errorMessage = string.IsNullOrWhiteSpace(stdErr)
                    ? $"sendmail exited with code {process.ExitCode}."
                    : stdErr.Trim();
                return false;
            }

            _maildirService.SaveSentCopy(message, account);

            if (replyTarget is not null)
            {
                _maildirService.MarkAsReplied(replyTarget, account);
            }

            errorMessage = null;
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Resolves the system mail domain from the configured mailname file (e.g. /etc/mailname),
    /// falling back to <see cref="Environment.MachineName"/> when the file does not exist or is empty.
    /// </summary>
    /// <returns>The resolved mail domain or the local machine name.</returns>
    private string ResolveSystemMailDomain()
    {
        if (!string.IsNullOrWhiteSpace(_config.MailnameFilePath) && File.Exists(_config.MailnameFilePath))
        {
            try
            {
                string content = File.ReadAllText(_config.MailnameFilePath).Trim();
                if (!string.IsNullOrWhiteSpace(content))
                {
                    int newlineIndex = content.IndexOfAny(new[] { '\r', '\n' });
                    string firstLine = newlineIndex >= 0
                        ? content.Substring(0, newlineIndex).Trim()
                        : content;
                    if (!string.IsNullOrWhiteSpace(firstLine))
                    {
                        return firstLine;
                    }
                }
            }
            catch (Exception)
            {
                // Fall back to Environment.MachineName if /etc/mailname is unreadable.
            }
        }

        return Environment.MachineName;
    }
}
