using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    /// <summary>
    /// Verifies Shift-range selection, shrinking around the anchor, Space toggling, Ctrl+A select-all,
    /// pruning, and action target resolution in InboxView.
    /// </summary>
    [Fact]
    public void InboxView_MultiSelection_ShiftRange_SpaceToggle_AndClear()
    {
        var date = new DateTimeOffset(2026, 11, 11, 10, 0, 0, TimeSpan.Zero);
        var items = new[]
        {
            CreateTestMail("m1@wallace.com", null, Array.Empty<string>(), "One", date, false),
            CreateTestMail("m2@wallace.com", null, Array.Empty<string>(), "Two", date, false),
            CreateTestMail("m3@wallace.com", null, Array.Empty<string>(), "Three", date, false),
            CreateTestMail("m4@wallace.com", null, Array.Empty<string>(), "Four", date, false),
            CreateTestMail("m5@wallace.com", null, Array.Empty<string>(), "Five", date, false)
        };

        var view = new InboxView();
        view.SelectedIndex = 1;

        // No marks -> GetActionTargets returns highlighted row only
        Assert.Single(view.GetActionTargets(items));
        Assert.Equal("m2@wallace.com", view.GetActionTargets(items)[0].MessageId);

        // Shift+Down twice from index 1 -> marks 1, 2, 3
        view.ExtendSelection(1, items);
        view.ExtendSelection(1, items);
        Assert.Equal(3, view.MarkedCount);
        Assert.Equal(new[] { "m2@wallace.com", "m3@wallace.com", "m4@wallace.com" },
            view.GetActionTargets(items).Select(i => i.MessageId).ToArray());

        // Shift+Up shrinks range back to 1, 2
        view.ExtendSelection(-1, items);
        Assert.Equal(2, view.MarkedCount);
        Assert.Equal(new[] { "m2@wallace.com", "m3@wallace.com" },
            view.GetActionTargets(items).Select(i => i.MessageId).ToArray());

        // Plain arrow move clears Shift range selection
        view.MoveSelection(1, items.Length);
        Assert.False(view.HasMarkedItems);
        Assert.Equal(3, view.SelectedIndex);

        // Space toggle marks non-adjacent items and plain arrow keeps them
        view.ToggleMarkCurrent(items);
        view.MoveSelection(-3, items.Length);
        view.ToggleMarkCurrent(items);
        Assert.Equal(2, view.MarkedCount);
        Assert.Equal(new[] { "m1@wallace.com", "m4@wallace.com" },
            view.GetActionTargets(items).Select(i => i.MessageId).ToArray());

        // Select All -> marks all 5; calling again clears
        view.ToggleSelectAll(items);
        Assert.Equal(5, view.MarkedCount);
        view.ToggleSelectAll(items);
        Assert.False(view.HasMarkedItems);

        // PruneSelection removes keys no longer in list
        view.ToggleSelectAll(items);
        view.PruneSelection(new[] { items[0], items[2] });
        Assert.Equal(2, view.MarkedCount);

        // Rendering with marked items keeps FROM and DATE aligned
        var buffer = new AnsiScreenBuffer(120, 24);
        var theme = new ColorTheme();
        var account = new MailAccount("joi@wallace.com", "Joi", "/var/mail/vhosts/wallace.com/joi/Maildir");
        view.Render(buffer, theme, account, items);
        Assert.Equal('▌', buffer.GetCell(0, 3).Character);
        Assert.Equal(' ', buffer.GetCell(0, 4).Character);
        Assert.Equal('▌', buffer.GetCell(0, 5).Character);
    }

    /// <summary>
    /// Verifies batch moving and trashing (including permanent deletion from Trash) for Maildir accounts.
    /// </summary>
    [Fact]
    public void MaildirService_BatchMoveAndTrash_Maildir()
    {
        string root = Path.Combine(Path.GetTempPath(), "nightpost-batch-maildir-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "new"));
            Directory.CreateDirectory(Path.Combine(root, "cur"));
            for (int i = 1; i <= 4; i++)
            {
                string mail = $"From: k@lapd.gov\nTo: joi@wallace.com\nSubject: Msg{i}\nMessage-ID: <bm{i}@wallace.com>\nDate: Mon, 09 Nov 2026 10:0{i}:00 +0000\n\nBody {i}\n";
                File.WriteAllText(Path.Combine(root, "cur", $"{100 + i}.M1P1.host:2,S"), mail);
            }

            var account = new MailAccount("joi@wallace.com", "Joi", root);
            var service = new MaildirService(new AppConfig());
            Assert.True(service.CreateFolder(account, "Archive", out _));

            IReadOnlyList<MailItem> inbox = service.LoadMailboxItems(account, out _);
            Assert.Equal(4, inbox.Count);

            // Batch move 2 items to .Archive
            int moved = service.MoveMails(new[] { inbox[0], inbox[2] }, account, ".Archive", out string? moveErr);
            Assert.Equal(2, moved);
            Assert.Null(moveErr);
            Assert.Equal(2, service.LoadMailboxItems(account, out _).Count);
            Assert.Equal(2, service.LoadFolderItems(account, ".Archive").Count);

            // Batch delete remaining 2 to .Trash
            IReadOnlyList<MailItem> remaining = service.LoadMailboxItems(account, out _);
            int trashed = service.MoveMultipleToTrash(remaining, account, out int permanentCount, out string? trashErr);
            Assert.Equal(2, trashed);
            Assert.Equal(0, permanentCount);
            Assert.Null(trashErr);
            Assert.Empty(service.LoadMailboxItems(account, out _));
            Assert.Equal(2, service.LoadFolderItems(account, ".Trash").Count);

            // Batch permanently delete from .Trash
            IReadOnlyList<MailItem> trashItems = service.LoadFolderItems(account, ".Trash");
            int deleted = service.MoveMultipleToTrash(trashItems, account, out int permDeleted, out string? delErr);
            Assert.Equal(2, deleted);
            Assert.Equal(2, permDeleted);
            Assert.Null(delErr);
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
    /// Verifies batch moving and permanent deletion for mbox accounts removes indices in descending order
    /// without shifting or corrupting remaining messages.
    /// </summary>
    [Fact]
    public void MaildirService_BatchMoveAndTrash_Mbox_NoIndexShift()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "nightpost-batch-mbox-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            string spool = Path.Combine(tempDir, "mail");
            string content =
                "From a@x Mon Nov  9 10:00:00 2026\nFrom: a@x\nTo: root\nSubject: Zero\nMessage-ID: <z0@x>\nDate: Mon, 09 Nov 2026 10:00:00 +0000\n\nBody0\n\n" +
                "From b@x Mon Nov  9 11:00:00 2026\nFrom: b@x\nTo: root\nSubject: One\nMessage-ID: <z1@x>\nDate: Mon, 09 Nov 2026 11:00:00 +0000\n\nBody1\n\n" +
                "From c@x Mon Nov  9 12:00:00 2026\nFrom: c@x\nTo: root\nSubject: Two\nMessage-ID: <z2@x>\nDate: Mon, 09 Nov 2026 12:00:00 +0000\n\nBody2\n\n" +
                "From d@x Mon Nov  9 13:00:00 2026\nFrom: d@x\nTo: root\nSubject: Three\nMessage-ID: <z3@x>\nDate: Mon, 09 Nov 2026 13:00:00 +0000\n\nBody3\n\n";
            File.WriteAllText(spool, content);

            var account = new MailAccount("root", "root", spool, isMbox: true, userHome: tempDir);
            var service = new MaildirService(new AppConfig());

            IReadOnlyList<MailItem> initial = service.LoadMailboxItems(account, out _);
            Assert.Equal(4, initial.Count);

            // Move indices 0 ("Zero") and 2 ("Two") in batch -> "One" and "Three" must remain intact
            int moved = service.MoveMails(new[] { initial[0], initial[2] }, account, MailFolderInfo.ARCHIVE_KEY, out string? moveErr);
            Assert.Equal(2, moved);
            Assert.Null(moveErr);

            IReadOnlyList<MailItem> remaining = service.LoadMailboxItems(account, out _);
            Assert.Equal(new[] { "One", "Three" }, remaining.Select(m => m.Subject).ToArray());

            IReadOnlyList<MailItem> archived = service.LoadFolderItems(account, MailFolderInfo.ARCHIVE_KEY);
            Assert.Equal(new[] { "Zero", "Two" }, archived.Select(m => m.Subject).ToArray());

            // Batch trash archived items, then batch permanently delete from Trash
            int trashed = service.MoveMultipleToTrash(archived, account, out int perm1, out string? trashErr);
            Assert.Equal(2, trashed);
            Assert.Equal(0, perm1);
            Assert.Null(trashErr);
            Assert.Empty(service.LoadFolderItems(account, MailFolderInfo.ARCHIVE_KEY));

            IReadOnlyList<MailItem> trashItems = service.LoadFolderItems(account, MailFolderInfo.TRASH_KEY);
            Assert.Equal(2, trashItems.Count);
            int deleted = service.MoveMultipleToTrash(trashItems, account, out int perm2, out string? delErr);
            Assert.Equal(2, deleted);
            Assert.Equal(2, perm2);
            Assert.Null(delErr);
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
    /// Verifies toggling an entire thread selects all messages in the conversation from either root or reply.
    /// </summary>
    [Fact]
    public void InboxView_ToggleThreadSelection_SelectsAndClearsWholeThread()
    {
        var date = new DateTimeOffset(2026, 11, 11, 10, 0, 0, TimeSpan.Zero);
        var root1 = CreateTestMail("t1-root@wallace.com", null, Array.Empty<string>(), "Thread 1", date, false);
        root1.ThreadDepth = 0;
        var reply1 = CreateTestMail("t1-r1@wallace.com", "t1-root@wallace.com", new[] { "t1-root@wallace.com" }, "Re: Thread 1", date.AddMinutes(5), false);
        reply1.ThreadDepth = 1;
        var reply2 = CreateTestMail("t1-r2@wallace.com", "t1-r1@wallace.com", new[] { "t1-root@wallace.com", "t1-r1@wallace.com" }, "Re: Thread 1", date.AddMinutes(10), false);
        reply2.ThreadDepth = 2;
        var root2 = CreateTestMail("t2-root@wallace.com", null, Array.Empty<string>(), "Thread 2", date.AddMinutes(20), false);
        root2.ThreadDepth = 0;

        var items = new[] { root1, reply1, reply2, root2 };
        var view = new InboxView();

        // Start cursor on a nested reply -> selects entire Thread 1 (indices 0, 1, 2)
        view.SelectedIndex = 2;
        int count = view.ToggleThreadSelection(items, out bool added);
        Assert.True(added);
        Assert.Equal(3, count);
        Assert.Equal(3, view.MarkedCount);
        Assert.Equal(new[] { "t1-root@wallace.com", "t1-r1@wallace.com", "t1-r2@wallace.com" },
            view.GetActionTargets(items).Select(i => i.MessageId).ToArray());

        // Toggle again from root -> clears entire Thread 1
        view.SelectedIndex = 0;
        int clearedCount = view.ToggleThreadSelection(items, out bool addedAgain);
        Assert.False(addedAgain);
        Assert.Equal(3, clearedCount);
        Assert.False(view.HasMarkedItems);
    }

    /// <summary>
    /// Verifies bulk MarkMultipleReadState updates both Maildir flags and mbox Status headers cleanly.
    /// </summary>
    [Fact]
    public void MaildirService_MarkMultipleReadState_MaildirAndMbox()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "nightpost-readstate-" + Guid.NewGuid().ToString("N"));
        try
        {
            // Maildir test
            string maildir = Path.Combine(tempRoot, "maildir");
            Directory.CreateDirectory(Path.Combine(maildir, "new"));
            Directory.CreateDirectory(Path.Combine(maildir, "cur"));
            for (int i = 1; i <= 2; i++)
            {
                string mail = $"From: k@lapd.gov\nTo: joi@wallace.com\nSubject: R{i}\nMessage-ID: <rs{i}@wallace.com>\nDate: Mon, 09 Nov 2026 10:0{i}:00 +0000\n\nBody {i}\n";
                File.WriteAllText(Path.Combine(maildir, "new", $"200{i}.M1P1.host"), mail);
            }

            var mdAccount = new MailAccount("joi@wallace.com", "Joi", maildir);
            var service = new MaildirService(new AppConfig());
            IReadOnlyList<MailItem> mdItems = service.LoadMailboxItems(mdAccount, out _);
            Assert.All(mdItems, m => Assert.True(m.IsUnread));

            int readUpdated = service.MarkMultipleReadState(mdItems, mdAccount, isUnread: false, out string? mdErr1);
            Assert.Equal(2, readUpdated);
            Assert.Null(mdErr1);
            Assert.All(service.LoadMailboxItems(mdAccount, out _), m => Assert.False(m.IsUnread));

            mdItems = service.LoadMailboxItems(mdAccount, out _);
            int unreadUpdated = service.MarkMultipleReadState(mdItems, mdAccount, isUnread: true, out string? mdErr2);
            Assert.Equal(2, unreadUpdated);
            Assert.Null(mdErr2);
            Assert.All(service.LoadMailboxItems(mdAccount, out _), m => Assert.True(m.IsUnread));

            // mbox test
            string mboxFile = Path.Combine(tempRoot, "mail");
            File.WriteAllText(
                mboxFile,
                "From a@x Mon Nov  9 10:00:00 2026\nFrom: a@x\nTo: root\nSubject: M1\nMessage-ID: <mb1@x>\nDate: Mon, 09 Nov 2026 10:00:00 +0000\n\nBody1\n\n" +
                "From b@x Mon Nov  9 11:00:00 2026\nFrom: b@x\nTo: root\nSubject: M2\nMessage-ID: <mb2@x>\nDate: Mon, 09 Nov 2026 11:00:00 +0000\n\nBody2\n\n");

            var mboxAccount = new MailAccount("root", "root", mboxFile, isMbox: true, userHome: tempRoot);
            IReadOnlyList<MailItem> mbItems = service.LoadMailboxItems(mboxAccount, out _);
            Assert.All(mbItems, m => Assert.True(m.IsUnread));

            Assert.Equal(2, service.MarkMultipleReadState(mbItems, mboxAccount, isUnread: false, out string? mbErr1));
            Assert.Null(mbErr1);
            Assert.All(service.LoadMailboxItems(mboxAccount, out _), m => Assert.False(m.IsUnread));

            mbItems = service.LoadMailboxItems(mboxAccount, out _);
            Assert.Equal(2, service.MarkMultipleReadState(mbItems, mboxAccount, isUnread: true, out string? mbErr2));
            Assert.Null(mbErr2);
            Assert.All(service.LoadMailboxItems(mboxAccount, out _), m => Assert.True(m.IsUnread));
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
    /// Verifies OverlayPickerView multi-select controls and OpenMailView saving only the chosen attachments.
    /// </summary>
    [Fact]
    public void Attachments_MultiSelectPicker_SavesOnlySelectedFiles()
    {
        string saveDir = Path.Combine(Path.GetTempPath(), "nightpost-attach-" + Guid.NewGuid().ToString("N"));
        try
        {
            var picker = new OverlayPickerView();
            var options = new[]
            {
                ("0", "a.txt", "0.1 KB"),
                ("1", "b.txt", "0.1 KB"),
                ("2", "c.txt", "0.1 KB")
            };
            picker.OpenMultiSelect("Select Attachments to Save", options, new[] { "0", "1", "2" });
            Assert.True(picker.IsMultiSelect);
            Assert.Equal(3, picker.CheckedKeys.Count);

            // Toggle middle item off
            picker.MoveSelection(1);
            picker.ToggleCurrentChecked();
            Assert.Equal(new[] { "0", "2" }, picker.CheckedKeys.ToArray());

            // Verify OpenMailView saves only indices 0 and 2
            var attachments = new[]
            {
                new MailAttachmentInfo("a.txt", "text/plain", 5, Encoding.UTF8.GetBytes("alpha")),
                new MailAttachmentInfo("b.txt", "text/plain", 4, Encoding.UTF8.GetBytes("beta")),
                new MailAttachmentInfo("c.txt", "text/plain", 5, Encoding.UTF8.GetBytes("gamma"))
            };
            var mail = new MailItem(
                "/tmp/fake",
                "att@wallace.com",
                null,
                Array.Empty<string>(),
                "Files",
                "Officer K",
                "Officer K <k@lapd.gov>",
                "k@lapd.gov",
                "joi@wallace.com",
                string.Empty,
                DateTimeOffset.UtcNow,
                isUnread: false,
                isReplied: false,
                isFromSentFolder: false,
                bodyText: "See attached",
                attachments: attachments);

            var openView = new OpenMailView();
            openView.Open(mail);
            openView.BeginAttachmentSavePrompt(saveDir, new[] { 0, 2 });
            openView.HandleAttachmentSaveKey(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false), out string? msg);

            Assert.Contains("Saved 2 attachment(s)", msg, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(saveDir, "a.txt")));
            Assert.False(File.Exists(Path.Combine(saveDir, "b.txt")));
            Assert.True(File.Exists(Path.Combine(saveDir, "c.txt")));
        }
        finally
        {
            if (Directory.Exists(saveDir))
            {
                Directory.Delete(saveDir, recursive: true);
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
