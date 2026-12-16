using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using MimeKit;
using Xunit;

using NightPost.Configuration;
using NightPost.Models;
using NightPost.Services;
using NightPost.UI;
using NightPost.UI.Views;

namespace NightPost.Tests;

/// <summary>
/// Unit and integration tests for NightPost threading, Maildir operations, HTML conversion, and TUI view rendering.
/// </summary>
public sealed class NightPostTests
{
    /// <summary>
    /// Verifies that ThreadBuilder nests replies from both Inbox and .Sent in chronological order with tree connectors and sequential IDs.
    /// </summary>
    [Fact]
    public void ThreadBuilder_BuildsNestedTreeWithSentRepliesAndSequentialIds()
    {
        var baseTime = new DateTimeOffset(2026, 11, 9, 12, 0, 0, TimeSpan.Zero);

        var rootMail = CreateTestMail(
            "msg-1@wallace.com",
            inReplyTo: null,
            references: Array.Empty<string>(),
            subject: "Server Alert",
            date: baseTime,
            isFromSent: false);

        var sentReply = CreateTestMail(
            "msg-2@wallace.com",
            inReplyTo: "msg-1@wallace.com",
            references: new[] { "msg-1@wallace.com" },
            subject: "Re: Server Alert",
            date: baseTime.AddMinutes(5),
            isFromSent: true);

        var nestedReply = CreateTestMail(
            "msg-3@wallace.com",
            inReplyTo: "msg-2@wallace.com",
            references: new[] { "msg-1@wallace.com", "msg-2@wallace.com" },
            subject: "Re: Server Alert",
            date: baseTime.AddMinutes(10),
            isFromSent: false);

        var builder = new ThreadBuilder();
        IReadOnlyList<MailItem> result = builder.BuildThreadedDisplayList(
            new[] { rootMail, nestedReply },
            new[] { sentReply });

        Assert.Equal(3, result.Count);
        Assert.Equal(1, result[0].SequentialId);
        Assert.Equal("msg-1@wallace.com", result[0].MessageId);
        Assert.Equal(string.Empty, result[0].ThreadPrefix);

        Assert.Equal(2, result[1].SequentialId);
        Assert.Equal("msg-2@wallace.com", result[1].MessageId);
        Assert.Equal("└─ ", result[1].ThreadPrefix);

        Assert.Equal(3, result[2].SequentialId);
        Assert.Equal("msg-3@wallace.com", result[2].MessageId);
        Assert.Equal("   └─ ", result[2].ThreadPrefix);
    }

    /// <summary>
    /// Verifies that HtmlTextConverter strips scripts/styles and converts paragraphs, lists, and links cleanly.
    /// </summary>
    [Fact]
    public void HtmlTextConverter_ConvertsHtmlToReadablePlainText()
    {
        string html = "<html><head><style>body{color:red}</style></head><body><p>Hello <b>World</b>!</p><ul><li>Item 1</li></ul><a href=\"https://wallace.com\">My Site</a></body></html>";
        string text = HtmlTextConverter.ConvertToPlainText(html);

        Assert.Contains("Hello World!", text, StringComparison.Ordinal);
        Assert.Contains("• Item 1", text, StringComparison.Ordinal);
        Assert.Contains("My Site (https://wallace.com)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("color:red", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Verifies that MaildirService reads unread messages from new/, marks them read in cur/ (:2,S), and moves deleted messages to .Trash/cur/ (:2,ST).
    /// </summary>
    [Fact]
    public void MaildirService_Lifecycle_ReadAndMoveToTrash()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "nightpost-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(tempRoot, "new"));
            Directory.CreateDirectory(Path.Combine(tempRoot, "cur"));
            Directory.CreateDirectory(Path.Combine(tempRoot, "tmp"));

            var account = new MailAccount("joi@wallace.com", "Joi", tempRoot);
            var config = new AppConfig();
            var service = new MaildirService(config);

            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress("Officer K", "k@lapd.gov"));
            mime.To.Add(new MailboxAddress("Joi", "joi@wallace.com"));
            mime.Subject = "Integration Test";
            mime.MessageId = "test-123@wallace.com";
            mime.Body = new TextPart("plain") { Text = "Test body content" };

            string newFilePath = Path.Combine(tempRoot, "new", "1794178121.M1P1.host");
            using (FileStream fs = File.Create(newFilePath))
            {
                mime.WriteTo(fs);
            }

            IReadOnlyList<MailItem> items = service.LoadMailboxItems(account, out _);
            Assert.Single(items);
            Assert.True(items[0].IsUnread);

            service.MarkAsRead(items[0], account);
            Assert.False(items[0].IsUnread);
            Assert.EndsWith(":2,S", items[0].FilePath, StringComparison.Ordinal);
            Assert.True(File.Exists(items[0].FilePath));

            service.MoveToTrash(items[0], account);
            Assert.Contains(".Trash", items[0].FilePath, StringComparison.Ordinal);
            Assert.EndsWith(":2,ST", items[0].FilePath, StringComparison.Ordinal);
            Assert.True(File.Exists(items[0].FilePath));

            IReadOnlyList<MailItem> remaining = service.LoadMailboxItems(account, out _);
            Assert.Empty(remaining);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    /// <summary>
    /// Verifies that InboxView ID jump prompt highlights the target row on first Enter and that all views render into AnsiScreenBuffer cleanly.
    /// </summary>
    [Fact]
    public void Views_RenderAndIdSelection_WorkCorrectly()
    {
        var buffer = new AnsiScreenBuffer(100, 30);
        var theme = new ColorTheme();
        var account = new MailAccount("joi@wallace.com", "Joi", "/var/mail/vhosts/wallace.com/joi/Maildir");

        var item1 = CreateTestMail("id1", null, Array.Empty<string>(), "First", DateTimeOffset.Now, false);
        item1.SequentialId = 1;
        var item2 = CreateTestMail("id2", null, Array.Empty<string>(), "Second", DateTimeOffset.Now, false);
        item2.SequentialId = 2;
        var list = new[] { item1, item2 };

        var inboxView = new InboxView();
        inboxView.AppendIdDigit('2');
        Assert.True(inboxView.IsEnteringId);
        Assert.Equal("2", inboxView.IdInputBuffer);

        bool jumped = inboxView.TryCommitIdJump(list, out string? feedback);
        Assert.True(jumped);
        Assert.False(inboxView.IsEnteringId);
        Assert.Equal(1, inboxView.SelectedIndex);
        Assert.NotNull(feedback);

        inboxView.Render(buffer, theme, account, list);

        var openView = new OpenMailView();
        openView.Open(item2);
        openView.Render(buffer, theme, account);

        var composeView = new ComposeMailView();
        composeView.StartReply(item2);
        Assert.True(composeView.IsTypingText);
        composeView.HandleKey(
            new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false),
            out bool send,
            out bool cancel,
            out bool quit);
        Assert.False(send);
        Assert.False(cancel);
        Assert.False(quit);
        Assert.StartsWith("q", composeView.BodyText, StringComparison.Ordinal);

        // Tab to the button fields and test that 'q' requests quit
        composeView.HandleKey(new ConsoleKeyInfo('\t', ConsoleKey.Tab, false, false, false), out _, out _, out _); // Send button
        composeView.HandleKey(new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false), out _, out _, out bool buttonQuit);
        Assert.True(buttonQuit);
        composeView.Render(buffer, theme, account);
    }

    /// <summary>
    /// Verifies that the root mbox spool is parsed, marked read via a Status header, and that deleting removes only the chosen message.
    /// </summary>
    [Fact]
    public void MboxSpool_LoadMarkReadAndDelete()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "nightpost-mbox-" + Guid.NewGuid().ToString("N"));
        string originalHome = Environment.GetEnvironmentVariable("HOME") ?? string.Empty;
        try
        {
            Directory.CreateDirectory(tempDir);
            Environment.SetEnvironmentVariable("HOME", tempDir);
            string spool = Path.Combine(tempDir, "mail");
            File.WriteAllText(
                spool,
                "From a@x Mon Nov  9 10:00:00 2026\nFrom: a@x\nTo: root\nSubject: One\nMessage-ID: <1@x>\nDate: Mon, 09 Nov 2026 10:00:00 +0000\n\nBody one\n\n" +
                "From b@x Mon Nov  9 11:00:00 2026\nFrom: b@x\nTo: root\nSubject: Two\nMessage-ID: <2@x>\nDate: Mon, 09 Nov 2026 11:00:00 +0000\n\nBody two\n\n");

            var account = new MailAccount("root", "root", spool, isMbox: true, userHome: tempDir);
            var service = new MaildirService(new AppConfig());

            IReadOnlyList<MailItem> items = service.LoadMailboxItems(account, out _);
            Assert.Equal(2, items.Count);
            Assert.True(items[0].IsUnread);

            service.MarkAsRead(items[0], account);
            Assert.Contains("Status: RO", File.ReadAllText(spool), StringComparison.Ordinal);
            Assert.False(service.LoadMailboxItems(account, out _)[0].IsUnread);

            service.MoveToTrash(items[0], account);
            IReadOnlyList<MailItem> remaining = service.LoadMailboxItems(account, out _);
            Assert.Single(remaining);
            Assert.Equal("Two", remaining[0].Subject);
        }
        finally
        {
            Environment.SetEnvironmentVariable("HOME", originalHome);
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    /// <summary>
    /// Verifies folder listing, loading a non-Inbox folder, and permanent deletion inside Trash.
    /// </summary>
    [Fact]
    public void Folders_ListLoadAndDeleteFromTrash()
    {
        string root = Path.Combine(Path.GetTempPath(), "nightpost-folders-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (string folder in new[] { string.Empty, ".Sent", ".Trash" })
            {
                Directory.CreateDirectory(Path.Combine(root, folder, "new"));
                Directory.CreateDirectory(Path.Combine(root, folder, "cur"));
            }

            string mail = "From: a@x\nTo: b@x\nSubject: Filed\nMessage-ID: <f@x>\nDate: Mon, 09 Nov 2026 10:00:00 +0000\n\nBody\n";
            File.WriteAllText(Path.Combine(root, ".Trash", "cur", "1.M1P1.host:2,ST"), mail);

            var account = new MailAccount("joi@wallace.com", "Joi", root);
            var service = new MaildirService(new AppConfig());

            IReadOnlyList<MailFolderInfo> folders = service.ListFolders(account);
            Assert.Equal("INBOX", folders[0].Key);
            Assert.Equal(".Sent", folders[1].Key);
            Assert.Equal(".Trash", folders[2].Key);
            Assert.Equal(1, folders[2].TotalCount);

            IReadOnlyList<MailItem> trashed = service.LoadFolderItems(account, ".Trash");
            Assert.Single(trashed);

            service.MoveToTrash(trashed[0], account);
            Assert.Empty(service.LoadFolderItems(account, ".Trash"));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>
    /// Verifies creating a folder and moving mail between folders in Maildir.
    /// </summary>
    [Fact]
    public void Folders_CreateAndMoveMail_Maildir()
    {
        string root = Path.Combine(Path.GetTempPath(), "nightpost-mv-maildir-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "new"));
            Directory.CreateDirectory(Path.Combine(root, "cur"));

            string mail = "From: a@x\nTo: b@x\nSubject: MoveTest\nMessage-ID: <mv1@x>\nDate: Mon, 09 Nov 2026 10:00:00 +0000\n\nMoveBody\n";
            string msgFile = Path.Combine(root, "cur", "100.M1P1.host:2,S");
            File.WriteAllText(msgFile, mail);

            var account = new MailAccount("joi@wallace.com", "Joi", root);
            var service = new MaildirService(new AppConfig());

            // Create new folder "Work"
            bool created = service.CreateFolder(account, "Work", out string? error);
            Assert.True(created);
            Assert.Null(error);

            // Load inbox
            IReadOnlyList<MailItem> inbox = service.LoadMailboxItems(account, out _);
            Assert.Single(inbox);

            // Move inbox item to .Work
            bool moved = service.MoveMail(inbox[0], account, ".Work", out string? moveError);
            Assert.True(moved);
            Assert.Null(moveError);

            // Inbox is now empty
            Assert.Empty(service.LoadMailboxItems(account, out _));

            // Work folder has the message
            IReadOnlyList<MailItem> workItems = service.LoadFolderItems(account, ".Work");
            Assert.Single(workItems);
            Assert.Equal("MoveTest", workItems[0].Subject);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>
    /// Verifies mbox folder listing (Inbox, Archive, Trash, Custom), creating custom mbox folders,
    /// moving mail between mbox folders, and keeping read mail in-place.
    /// </summary>
    [Fact]
    public void Folders_CreateAndMoveMail_Mbox()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "nightpost-mv-mbox-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            string spool = Path.Combine(tempDir, "mail");
            string mboxArchive = Path.Combine(tempDir, "mbox");
            File.WriteAllText(spool, "From a@x Mon Nov  9 10:00:00 2026\nFrom: a@x\nTo: root\nSubject: KeepReadInPlace\nMessage-ID: <s1@x>\nDate: Mon, 09 Nov 2026 10:00:00 +0000\n\nBody1\n\n" +
                                   "From b@x Mon Nov  9 11:00:00 2026\nFrom: b@x\nTo: root\nSubject: MoveToArchive\nMessage-ID: <s2@x>\nDate: Mon, 09 Nov 2026 11:00:00 +0000\n\nBody2\n\n");

            var account = new MailAccount("root", "root", spool, isMbox: true, userHome: tempDir);
            var service = new MaildirService(new AppConfig());

            // 1. Verify read mail stays in spool with Status: RO
            IReadOnlyList<MailItem> initialSpool = service.LoadMailboxItems(account, out _);
            Assert.Equal(2, initialSpool.Count);
            service.MarkAsRead(initialSpool[0], account);
            Assert.Contains("Status: RO", File.ReadAllText(spool), StringComparison.Ordinal);
            // Spool still has 2 messages
            Assert.Equal(2, service.LoadMailboxItems(account, out _).Count);

            // 2. Folder list has Inbox, Archive, Trash
            IReadOnlyList<MailFolderInfo> folders = service.ListFolders(account);
            Assert.Equal(3, folders.Count);
            Assert.Equal(MailFolderInfo.INBOX_KEY, folders[0].Key);
            Assert.Equal(MailFolderInfo.ARCHIVE_KEY, folders[1].Key);
            Assert.Equal(MailFolderInfo.TRASH_KEY, folders[2].Key);

            // 3. Create a custom mbox folder "Projects"
            bool created = service.CreateFolder(account, "Projects", out string? error);
            Assert.True(created);
            Assert.Null(error);
            Assert.True(File.Exists(Path.Combine(tempDir, ".nightpost", "folders", "Projects.mbox")));

            // Folder list now has 4 folders
            folders = service.ListFolders(account);
            Assert.Equal(4, folders.Count);
            Assert.Equal("MBOX:Projects", folders[3].Key);

            // 4. Move second mail to Archive
            IReadOnlyList<MailItem> spoolItems = service.LoadMailboxItems(account, out _);
            bool moved = service.MoveMail(spoolItems[1], account, MailFolderInfo.ARCHIVE_KEY, out string? moveErr);
            Assert.True(moved);
            Assert.Null(moveErr);

            // Spool now has 1 mail left
            IReadOnlyList<MailItem> remainingSpool = service.LoadMailboxItems(account, out _);
            Assert.Single(remainingSpool);
            Assert.Equal("KeepReadInPlace", remainingSpool[0].Subject);

            // Archive has the moved mail
            IReadOnlyList<MailItem> archiveItems = service.LoadFolderItems(account, MailFolderInfo.ARCHIVE_KEY);
            Assert.Single(archiveItems);
            Assert.Equal("MoveToArchive", archiveItems[0].Subject);

            // 5. Move from Archive to custom folder Projects
            bool movedToProj = service.MoveMail(archiveItems[0], account, "MBOX:Projects", out string? projErr);
            Assert.True(movedToProj);
            Assert.Null(projErr);
            Assert.Empty(service.LoadFolderItems(account, MailFolderInfo.ARCHIVE_KEY));
            IReadOnlyList<MailItem> projItems = service.LoadFolderItems(account, "MBOX:Projects");
            Assert.Single(projItems);
            Assert.Equal("MoveToArchive", projItems[0].Subject);

            // 6. Delete from Projects -> moves to Trash
            service.MoveToTrash(projItems[0], account);
            Assert.Empty(service.LoadFolderItems(account, "MBOX:Projects"));
            IReadOnlyList<MailItem> trashItems = service.LoadFolderItems(account, MailFolderInfo.TRASH_KEY);
            Assert.Single(trashItems);

            // 7. Delete from Trash -> permanent delete
            service.MoveToTrash(trashItems[0], account);
            Assert.Empty(service.LoadFolderItems(account, MailFolderInfo.TRASH_KEY));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    /// <summary>
    /// Verifies that ColorUtils correctly calculates visual width for ASCII, Latin, wide emoji, and surrogate pairs.
    /// </summary>
    [Fact]
    public void ColorUtils_GetVisualWidth_CalculatesAccurateColumnWidths()
    {
        Assert.Equal(5, ColorUtils.GetVisualWidth("hello"));
        Assert.Equal(3, ColorUtils.GetVisualWidth("æøå"));
        Assert.Equal(2, ColorUtils.GetVisualWidth("✅"));
        Assert.Equal(2, ColorUtils.GetVisualWidth("🍺"));
        Assert.Equal(0, ColorUtils.GetVisualWidth("\uFE0F"));

        string testSubject = "[test] ✅ UTF-8 subject æøå";
        Assert.Equal(26, testSubject.Length);
        Assert.Equal(27, ColorUtils.GetVisualWidth(testSubject));
    }

    /// <summary>
    /// Verifies that ColorUtils.Truncate truncates based on visual column width rather than UTF-16 code units.
    /// </summary>
    [Fact]
    public void ColorUtils_Truncate_TruncatesByVisualWidth()
    {
        string subject = "[test] ✅ UTF-8 subject æøå";
        string truncated = ColorUtils.Truncate(subject, 10);

        Assert.True(ColorUtils.GetVisualWidth(truncated) <= 10);
        Assert.EndsWith("…", truncated, StringComparison.Ordinal);
    }

    /// <summary>
    /// Verifies that AnsiScreenBuffer marks continuation cells for wide characters and maintains cell grid alignment.
    /// </summary>
    [Fact]
    public void AnsiScreenBuffer_MarksContinuationCells_AndMaintainsAlignment()
    {
        var buffer = new AnsiScreenBuffer(80, 24);
        buffer.Clear("#FFFFFF", "#000000");

        buffer.WriteText(0, 0, "[test] ✅ UTF-8", "#FFFFFF", "#000000");

        // Cell 6 is ' '
        Assert.Equal(' ', buffer.GetCell(6, 0).Character);
        Assert.False(buffer.GetCell(6, 0).IsContinuation);

        // Cell 7 is '✅' (Rune 0x2705)
        Assert.Equal(0x2705, buffer.GetCell(7, 0).Rune.Value);
        Assert.False(buffer.GetCell(7, 0).IsContinuation);

        // Cell 8 is the continuation cell
        Assert.True(buffer.GetCell(8, 0).IsContinuation);

        // Cell 9 is ' '
        Assert.Equal(' ', buffer.GetCell(9, 0).Character);
        Assert.False(buffer.GetCell(9, 0).IsContinuation);

        // Cell 10 is 'U'
        Assert.Equal('U', buffer.GetCell(10, 0).Character);
        Assert.False(buffer.GetCell(10, 0).IsContinuation);
    }

    /// <summary>
    /// Verifies that InboxView places FROM and DATE columns at identical coordinates across rows containing wide emoji subjects.
    /// </summary>
    [Fact]
    public void InboxView_AlignsFromAndDateColumns_AcrossWideEmojiSubjects()
    {
        var buffer = new AnsiScreenBuffer(120, 24);
        var theme = new ColorTheme
        {
            Name = "Default",
            Background = "#000000",
            ReadForeground = "#FFFFFF",
            UnreadForeground = "#00FF00",
            HeaderForeground = "#FFFFFF",
            HeaderBackground = "#222222",
            StatusBarForeground = "#FFFFFF",
            StatusBarBackground = "#111111",
            BorderColor = "#444444",
            AccentColor = "#3399FF",
            ThreadBranchColor = "#888888",
            SelectionForeground = "#000000",
            SelectionBackground = "#FFFFFF",
            MutedForeground = "#666666"
        };
        var account = new MailAccount("root@localhost", "root", "/var/mail/mail");

        var date = new DateTimeOffset(2026, 11, 11, 10, 0, 0, TimeSpan.Zero);
        var mailWithEmoji = CreateTestMail("msg-1", null, Array.Empty<string>(), "[test] ✅ UTF-8 subject æøå", date, false);
        var normalMail = CreateTestMail("msg-2", null, Array.Empty<string>(), "Standard ASCII subject line", date, false);

        var items = new[] { mailWithEmoji, normalMail };
        var inboxView = new InboxView();
        inboxView.Render(buffer, theme, account, items);

        int fromColX = 8 + (120 - 6 - 28 - 17 - 6) + 2;
        int dateColX = 120 - 17 - 1;

        // Row 3 is item 0 (mailWithEmoji)
        // Row 4 is item 1 (normalMail)
        Assert.Equal('O', buffer.GetCell(fromColX, 3).Character);
        Assert.Equal('O', buffer.GetCell(fromColX, 4).Character);

        Assert.Equal('2', buffer.GetCell(dateColX, 3).Character);
        Assert.Equal('2', buffer.GetCell(dateColX, 4).Character);
    }

    /// <summary>
    /// Verifies that SendmailService qualifies bare local account names using MailnameFilePath (/etc/mailname)
    /// and falls back to Environment.MachineName when the mailname file is absent.
    /// </summary>
    [Fact]
    public void SendmailService_QualifiesLocalAccountWithMailname_AndFallsBackToMachineName()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "nightpost-sendmail-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            string spool = Path.Combine(tempDir, "mail");
            File.WriteAllText(spool, string.Empty);

            string capturedMailPath = Path.Combine(tempDir, "captured.eml");
            string mockSendmailPath = Path.Combine(tempDir, "mock-sendmail.sh");
            File.WriteAllText(mockSendmailPath, $"#!/bin/sh\ncat > \"{capturedMailPath}\"\n");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(
                    mockSendmailPath,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            string mailnameFile = Path.Combine(tempDir, "mailname");
            File.WriteAllText(mailnameFile, "wallace.com\n");

            var account = new MailAccount("root", "root", spool, isMbox: true, userHome: tempDir);

            // 1. With mailname file present -> uses wallace.com
            var configWithMailname = new AppConfig
            {
                SendmailPath = mockSendmailPath,
                MailnameFilePath = mailnameFile
            };
            var sendmailWithMailname = new SendmailService(configWithMailname, new MaildirService(configWithMailname));
            bool sent1 = sendmailWithMailname.SendEmail(account, "joi@wallace.com", string.Empty, "Test 1", "Body 1", null, out string? err1);
            Assert.True(sent1);
            Assert.Null(err1);
            Assert.Contains("root@wallace.com", File.ReadAllText(capturedMailPath), StringComparison.Ordinal);

            // 2. With mailname file missing -> falls back to Environment.MachineName
            var configFallback = new AppConfig
            {
                SendmailPath = mockSendmailPath,
                MailnameFilePath = Path.Combine(tempDir, "nonexistent-mailname")
            };
            var sendmailFallback = new SendmailService(configFallback, new MaildirService(configFallback));
            bool sent2 = sendmailFallback.SendEmail(account, "joi@wallace.com", string.Empty, "Test 2", "Body 2", null, out string? err2);
            Assert.True(sent2);
            Assert.Null(err2);
            Assert.Contains($"root@{Environment.MachineName}", File.ReadAllText(capturedMailPath), StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static MailItem CreateTestMail(
        string messageId,
        string? inReplyTo,
        IReadOnlyList<string> references,
        string subject,
        DateTimeOffset date,
        bool isFromSent)
    {
        return new MailItem(
            "/tmp/fake",
            messageId,
            inReplyTo,
            references,
            subject,
            "Officer K",
            "Officer K <k@lapd.gov>",
            "k@lapd.gov",
            "joi@wallace.com",
            string.Empty,
            date,
            isUnread: !isFromSent,
            isReplied: false,
            isFromSentFolder: isFromSent,
            bodyText: "Hello from test",
            attachments: Array.Empty<MailAttachmentInfo>());
    }
}
