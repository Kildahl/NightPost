using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

using MimeKit;

using NightPost.Configuration;
using NightPost.Models;

namespace NightPost.Services;

/// <summary>
/// Implements direct filesystem access to Dovecot Maildir++ directories and mbox spools while preserving vmail file ownership.
/// </summary>
public sealed class MaildirService : IMaildirService
{
    private static readonly Lazy<(int Uid, int Gid)?> DetectedVmailIds = new Lazy<(int Uid, int Gid)?>(DetectVmailFromPasswd);
    private readonly AppConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="MaildirService"/> class.
    /// </summary>
    /// <param name="config">The application configuration.</param>
    public MaildirService(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
    }

    /// <inheritdoc />
    public IReadOnlyList<MailItem> LoadMailboxItems(MailAccount account, out IReadOnlyList<MailItem> sentMessages)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (account.IsMbox)
        {
            sentMessages = new List<MailItem>(); return LoadMboxFile(account.MaildirPath);
        }

        var inboxItems = new List<MailItem>();
        var sentItems = new List<MailItem>();

        string newDir = Path.Combine(account.MaildirPath, "new");
        string curDir = Path.Combine(account.MaildirPath, "cur");

        LoadDirectoryMessages(newDir, isNewDirectory: true, isFromSentFolder: false, inboxItems);
        LoadDirectoryMessages(curDir, isNewDirectory: false, isFromSentFolder: false, inboxItems);

        string sentNewDir = Path.Combine(account.MaildirPath, ".Sent", "new");
        string sentCurDir = Path.Combine(account.MaildirPath, ".Sent", "cur");

        LoadDirectoryMessages(sentNewDir, isNewDirectory: false, isFromSentFolder: true, sentItems);
        LoadDirectoryMessages(sentCurDir, isNewDirectory: false, isFromSentFolder: true, sentItems);

        sentMessages = sentItems;
        return inboxItems;
    }

    /// <inheritdoc />
    public IReadOnlyList<MailFolderInfo> ListFolders(MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);

        var folders = new List<MailFolderInfo>();

        if (account.IsMbox)
        {
            folders.Add(CountMbox(account.MaildirPath, MailFolderInfo.INBOX_KEY, "Inbox"));

            string archivePath = Path.Combine(account.UserHome, "mbox");
            folders.Add(CountMbox(archivePath, MailFolderInfo.ARCHIVE_KEY, "Archive"));

            string trashPath = GetTrashMboxPath(account);
            folders.Add(CountMbox(trashPath, MailFolderInfo.TRASH_KEY, "Trash"));

            string customFoldersDir = GetCustomFoldersDir(account);
            if (Directory.Exists(customFoldersDir))
            {
                string[] files = Directory.GetFiles(customFoldersDir, "*.mbox");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    folders.Add(CountMbox(file, $"MBOX:{name}", name));
                }
            }

            return folders;
        }

        folders.Add(CountFolder(account.MaildirPath, MailFolderInfo.INBOX_KEY, "Inbox"));

        string[] subDirs = Directory.GetDirectories(account.MaildirPath, ".*");
        var extra = new List<MailFolderInfo>();
        foreach (string dir in subDirs)
        {
            string key = Path.GetFileName(dir);
            if (!Directory.Exists(Path.Combine(dir, "cur")) || !Directory.Exists(Path.Combine(dir, "new")))
            {
                continue;
            }

            string display = key.TrimStart('.').Replace('.', '/');
            extra.Add(CountFolder(dir, key, display));
        }

        string[] preferredOrder = { ".Drafts", ".Sent", ".Junk", ".Trash" };
        foreach (string preferred in preferredOrder)
        {
            MailFolderInfo? match = extra.Find(f => string.Equals(f.Key, preferred, StringComparison.Ordinal));
            if (match is not null)
            {
                folders.Add(match);
                extra.Remove(match);
            }
        }

        extra.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
        folders.AddRange(extra);
        return folders;
    }

    /// <inheritdoc />
    public IReadOnlyList<MailItem> LoadFolderItems(MailAccount account, string folderKey)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(folderKey);

        if (account.IsMbox)
        {
            if (string.Equals(folderKey, MailFolderInfo.INBOX_KEY, StringComparison.Ordinal))
            {
                return LoadMboxFile(account.MaildirPath);
            }

            if (string.Equals(folderKey, MailFolderInfo.ARCHIVE_KEY, StringComparison.Ordinal))
            {
                return LoadMboxFile(Path.Combine(account.UserHome, "mbox"));
            }

            if (string.Equals(folderKey, MailFolderInfo.TRASH_KEY, StringComparison.Ordinal))
            {
                return LoadMboxFile(GetTrashMboxPath(account));
            }

            if (folderKey.StartsWith("MBOX:", StringComparison.Ordinal))
            {
                string name = folderKey.Substring(5);
                return LoadMboxFile(Path.Combine(GetCustomFoldersDir(account), $"{name}.mbox"));
            }

            return Array.Empty<MailItem>();
        }

        if (string.Equals(folderKey, MailFolderInfo.INBOX_KEY, StringComparison.Ordinal))
        {
            return LoadMailboxItems(account, out _);
        }

        if (!folderKey.StartsWith('.')
            || folderKey.Contains('/', StringComparison.Ordinal)
            || folderKey.Contains("..", StringComparison.Ordinal))
        {
            return Array.Empty<MailItem>();
        }

        string folderRoot = Path.Combine(account.MaildirPath, folderKey);
        bool isSent = string.Equals(folderKey, ".Sent", StringComparison.Ordinal);
        bool isTrash = string.Equals(folderKey, ".Trash", StringComparison.Ordinal);

        var items = new List<MailItem>();
        LoadDirectoryMessages(Path.Combine(folderRoot, "new"), isNewDirectory: true, isFromSentFolder: isSent, items, includeTrashed: isTrash);
        LoadDirectoryMessages(Path.Combine(folderRoot, "cur"), isNewDirectory: false, isFromSentFolder: isSent, items, includeTrashed: isTrash);
        return items;
    }

    /// <inheritdoc />
    public bool CreateFolder(MailAccount account, string folderName, out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (string.IsNullOrWhiteSpace(folderName))
        {
            errorMessage = "Folder name cannot be empty.";
            return false;
        }

        string sanitized = folderName.Trim();
        char[] invalidChars = Path.GetInvalidFileNameChars();
        if (sanitized.IndexOfAny(invalidChars) >= 0 || sanitized.Contains("..", StringComparison.Ordinal))
        {
            errorMessage = "Folder name contains invalid characters.";
            return false;
        }

        try
        {
            if (account.IsMbox)
            {
                string customDir = GetCustomFoldersDir(account);
                Directory.CreateDirectory(customDir);

                string targetFile = Path.Combine(customDir, $"{sanitized}.mbox");
                if (File.Exists(targetFile))
                {
                    errorMessage = $"Folder '{sanitized}' already exists.";
                    return false;
                }

                File.WriteAllBytes(targetFile, Array.Empty<byte>());
                errorMessage = null;
                return true;
            }
            else
            {
                string dirName = "." + sanitized.TrimStart('.');
                string targetDir = Path.Combine(account.MaildirPath, dirName);
                if (Directory.Exists(targetDir))
                {
                    errorMessage = $"Folder '{sanitized}' already exists.";
                    return false;
                }

                EnsureDirectoryWithOwnership(targetDir, account.MaildirPath);
                EnsureDirectoryWithOwnership(Path.Combine(targetDir, "cur"), account.MaildirPath);
                EnsureDirectoryWithOwnership(Path.Combine(targetDir, "new"), account.MaildirPath);
                EnsureDirectoryWithOwnership(Path.Combine(targetDir, "tmp"), account.MaildirPath);

                errorMessage = null;
                return true;
            }
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    /// <inheritdoc />
    public bool MoveMail(MailItem item, MailAccount account, string destinationFolderKey, out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(destinationFolderKey);

        try
        {
            if (account.IsMbox)
            {
                string? destFile = ResolveMboxDestinationFile(account, destinationFolderKey, out errorMessage);
                if (destFile is null)
                {
                    return false;
                }

                string sourceFile = !string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath)
                    ? item.FilePath
                    : account.MaildirPath;

                if (string.Equals(sourceFile, destFile, StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "Message is already in this folder.";
                    return false;
                }

                List<string> chunks = MboxStore.ReadChunks(sourceFile);
                if (item.MboxIndex < 0 || item.MboxIndex >= chunks.Count)
                {
                    errorMessage = "Message could not be found in source file.";
                    return false;
                }

                string chunk = chunks[item.MboxIndex];
                string? destDir = Path.GetDirectoryName(destFile);
                if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                {
                    Directory.CreateDirectory(destDir);
                }

                MboxStore.AppendChunk(destFile, chunk);

                chunks.RemoveAt(item.MboxIndex);
                MboxStore.WriteChunks(sourceFile, chunks);

                item.FilePath = destFile;
                errorMessage = null;
                return true;
            }
            else
            {
                string destRoot = string.Equals(destinationFolderKey, MailFolderInfo.INBOX_KEY, StringComparison.Ordinal)
                    ? account.MaildirPath
                    : Path.Combine(account.MaildirPath, destinationFolderKey);

                string destCur = Path.Combine(destRoot, "cur");
                EnsureDirectoryWithOwnership(destRoot, account.MaildirPath);
                EnsureDirectoryWithOwnership(destCur, account.MaildirPath);
                EnsureDirectoryWithOwnership(Path.Combine(destRoot, "new"), account.MaildirPath);
                EnsureDirectoryWithOwnership(Path.Combine(destRoot, "tmp"), account.MaildirPath);

                string fileName = Path.GetFileName(item.FilePath);
                string destPath = Path.Combine(destCur, fileName);

                if (string.Equals(item.FilePath, destPath, StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "Message is already in this folder.";
                    return false;
                }

                File.Move(item.FilePath, destPath, overwrite: true);
                ApplyOwnershipIfNeeded(destPath, account.MaildirPath);
                item.FilePath = destPath;

                errorMessage = null;
                return true;
            }
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    /// <inheritdoc />
    public int MoveMails(IReadOnlyList<MailItem> items, MailAccount account, string destinationFolderKey, out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(destinationFolderKey);

        errorMessage = null;
        if (items.Count == 0)
        {
            return 0;
        }

        if (account.IsMbox)
        {
            string? destFile = ResolveMboxDestinationFile(account, destinationFolderKey, out errorMessage);
            if (destFile is null)
            {
                return 0;
            }

            return MoveMboxItemsBatch(items, account, destFile, permanentlyDeleteMatchingDest: false, out _, out errorMessage);
        }

        int movedCount = 0;
        foreach (MailItem item in items)
        {
            if (MoveMail(item, account, destinationFolderKey, out string? itemError))
            {
                movedCount++;
            }
            else if (errorMessage is null && !string.IsNullOrEmpty(itemError))
            {
                errorMessage = itemError;
            }
        }

        return movedCount;
    }

    /// <inheritdoc />
    public int MoveMultipleToTrash(
        IReadOnlyList<MailItem> items,
        MailAccount account,
        out int permanentlyDeletedCount,
        out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(account);

        permanentlyDeletedCount = 0;
        errorMessage = null;
        if (items.Count == 0)
        {
            return 0;
        }

        if (account.IsMbox)
        {
            string trashPath = GetTrashMboxPath(account);
            return MoveMboxItemsBatch(items, account, trashPath, permanentlyDeleteMatchingDest: true, out permanentlyDeletedCount, out errorMessage);
        }

        string trashRoot = Path.Combine(account.MaildirPath, ".Trash");
        int processedCount = 0;

        foreach (MailItem item in items)
        {
            try
            {
                string? currentFolderRoot = Path.GetDirectoryName(Path.GetDirectoryName(item.FilePath));
                bool isPermanent = string.Equals(currentFolderRoot, trashRoot, StringComparison.OrdinalIgnoreCase);

                MoveToTrash(item, account);
                processedCount++;
                if (isPermanent)
                {
                    permanentlyDeletedCount++;
                }
            }
            catch (Exception ex)
            {
                errorMessage ??= ex.Message;
            }
        }

        return processedCount;
    }

    /// <summary>
    /// Resolves the filesystem path for an mbox destination folder key.
    /// </summary>
    /// <param name="account">The owning mbox account.</param>
    /// <param name="destinationFolderKey">The destination folder key.</param>
    /// <param name="errorMessage">Outputs an error message if the key is unknown.</param>
    /// <returns>The resolved mbox path, or null if invalid.</returns>
    private static string? ResolveMboxDestinationFile(MailAccount account, string destinationFolderKey, out string? errorMessage)
    {
        errorMessage = null;
        if (string.Equals(destinationFolderKey, MailFolderInfo.INBOX_KEY, StringComparison.Ordinal))
        {
            return account.MaildirPath;
        }

        if (string.Equals(destinationFolderKey, MailFolderInfo.ARCHIVE_KEY, StringComparison.Ordinal))
        {
            return Path.Combine(account.UserHome, "mbox");
        }

        if (string.Equals(destinationFolderKey, MailFolderInfo.TRASH_KEY, StringComparison.Ordinal))
        {
            return GetTrashMboxPath(account);
        }

        if (destinationFolderKey.StartsWith("MBOX:", StringComparison.Ordinal))
        {
            string name = destinationFolderKey.Substring(5);
            return Path.Combine(GetCustomFoldersDir(account), $"{name}.mbox");
        }

        errorMessage = "Unknown destination folder.";
        return null;
    }

    /// <summary>
    /// Moves or permanently deletes multiple mbox messages grouped by source file, rewriting each file once
    /// and removing chunks in descending index order to avoid index shifts.
    /// </summary>
    /// <param name="items">The mbox items to process.</param>
    /// <param name="account">The owning mbox account.</param>
    /// <param name="destFile">The target mbox file path (e.g. Archive, Trash, or custom folder).</param>
    /// <param name="permanentlyDeleteMatchingDest">True to permanently remove items already in <paramref name="destFile"/>.</param>
    /// <param name="permanentlyDeletedCount">Outputs the number of permanently deleted items.</param>
    /// <param name="errorMessage">Outputs the first error message encountered, if any.</param>
    /// <returns>The total number of messages moved or permanently deleted.</returns>
    private static int MoveMboxItemsBatch(
        IReadOnlyList<MailItem> items,
        MailAccount account,
        string destFile,
        bool permanentlyDeleteMatchingDest,
        out int permanentlyDeletedCount,
        out string? errorMessage)
    {
        permanentlyDeletedCount = 0;
        errorMessage = null;
        int totalProcessed = 0;

        var groupedBySource = new Dictionary<string, List<MailItem>>(StringComparer.OrdinalIgnoreCase);
        foreach (MailItem item in items)
        {
            string sourceFile = !string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath)
                ? item.FilePath
                : account.MaildirPath;

            if (!groupedBySource.TryGetValue(sourceFile, out List<MailItem>? group))
            {
                group = new List<MailItem>();
                groupedBySource[sourceFile] = group;
            }

            group.Add(item);
        }

        foreach (KeyValuePair<string, List<MailItem>> entry in groupedBySource)
        {
            string sourceFile = entry.Key;
            List<MailItem> groupItems = entry.Value;
            bool sameFile = string.Equals(sourceFile, destFile, StringComparison.OrdinalIgnoreCase);

            if (sameFile && !permanentlyDeleteMatchingDest)
            {
                errorMessage ??= "Message is already in this folder.";
                continue;
            }

            try
            {
                List<string> chunks = MboxStore.ReadChunks(sourceFile);
                var validItemsByIndex = new SortedDictionary<int, MailItem>();

                foreach (MailItem item in groupItems)
                {
                    if (item.MboxIndex >= 0 && item.MboxIndex < chunks.Count && !validItemsByIndex.ContainsKey(item.MboxIndex))
                    {
                        validItemsByIndex[item.MboxIndex] = item;
                    }
                    else if (item.MboxIndex < 0 || item.MboxIndex >= chunks.Count)
                    {
                        errorMessage ??= "Message could not be found in source file.";
                    }
                }

                if (validItemsByIndex.Count == 0)
                {
                    continue;
                }

                if (!sameFile)
                {
                    string? destDir = Path.GetDirectoryName(destFile);
                    if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                    {
                        Directory.CreateDirectory(destDir);
                    }

                    // Append in ascending order to preserve relative order in destination mbox.
                    foreach (KeyValuePair<int, MailItem> kvp in validItemsByIndex)
                    {
                        MboxStore.AppendChunk(destFile, chunks[kvp.Key]);
                        kvp.Value.FilePath = destFile;
                    }
                }

                // Remove in descending index order so earlier removals never shift remaining indices.
                List<int> indicesDesc = new List<int>(validItemsByIndex.Keys);
                indicesDesc.Sort((a, b) => b.CompareTo(a));
                foreach (int idx in indicesDesc)
                {
                    chunks.RemoveAt(idx);
                }

                MboxStore.WriteChunks(sourceFile, chunks);

                totalProcessed += validItemsByIndex.Count;
                if (sameFile && permanentlyDeleteMatchingDest)
                {
                    permanentlyDeletedCount += validItemsByIndex.Count;
                }
            }
            catch (Exception ex)
            {
                errorMessage ??= ex.Message;
            }
        }

        return totalProcessed;
    }

    /// <summary>
    /// Counts total and unread messages of a Maildir folder.
    /// </summary>
    /// <param name="folderRoot">The folder root (contains new/ and cur/).</param>
    /// <param name="key">The folder key.</param>
    /// <param name="displayName">The display name.</param>
    /// <returns>The folder summary.</returns>
    private static MailFolderInfo CountFolder(string folderRoot, string key, string displayName)
    {
        int unread = 0;
        int total = 0;

        string newDir = Path.Combine(folderRoot, "new");
        if (Directory.Exists(newDir))
        {
            int count = Directory.GetFiles(newDir).Length;
            total += count;
            unread += count;
        }

        string curDir = Path.Combine(folderRoot, "cur");
        if (Directory.Exists(curDir))
        {
            foreach (string file in Directory.GetFiles(curDir))
            {
                total++;
                if (!ExtractMaildirFlags(Path.GetFileName(file)).Contains('S', StringComparison.Ordinal))
                {
                    unread++;
                }
            }
        }

        bool isTrashOrSent = key is ".Trash" or ".Sent";
        return new MailFolderInfo(key, displayName, total, isTrashOrSent ? 0 : unread);
    }

    /// <summary>
    /// Counts total and unread messages of an mbox file.
    /// </summary>
    /// <param name="filePath">The mbox file path.</param>
    /// <param name="key">The folder key.</param>
    /// <param name="displayName">The display name.</param>
    /// <returns>The folder summary.</returns>
    private static MailFolderInfo CountMbox(string filePath, string key, string displayName)
    {
        if (!File.Exists(filePath))
        {
            return new MailFolderInfo(key, displayName, 0, 0);
        }

        int total = 0;
        int unread = 0;
        bool isTrash = key == MailFolderInfo.TRASH_KEY;

        try
        {
            List<string> chunks = MboxStore.ReadChunks(filePath);
            total = chunks.Count;
            if (!isTrash)
            {
                for (int i = 0; i < chunks.Count; i++)
                {
                    try
                    {
                        MimeMessage message = MboxStore.ParseChunk(chunks[i]);
                        string status = message.Headers["Status"] ?? string.Empty;
                        if (!status.Contains('R', StringComparison.OrdinalIgnoreCase))
                        {
                            unread++;
                        }
                    }
                    catch
                    {
                        // Ignore parse error
                    }
                }
            }
        }
        catch
        {
            // Ignore read error
        }

        return new MailFolderInfo(key, displayName, total, unread);
    }

    /// <summary>
    /// Returns the cur/ directory that belongs to the folder a message currently lives in.
    /// </summary>
    /// <param name="item">The message.</param>
    /// <param name="account">The owning account.</param>
    /// <returns>The folder's cur/ directory path.</returns>
    private static string GetCurDirectoryFor(MailItem item, MailAccount account)
    {
        string? messageDir = Path.GetDirectoryName(item.FilePath);
        string? folderRoot = messageDir is null ? null : Path.GetDirectoryName(messageDir);
        return folderRoot is null
            ? Path.Combine(account.MaildirPath, "cur")
            : Path.Combine(folderRoot, "cur");
    }

    /// <inheritdoc />
    public void MarkAsRead(MailItem item, MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(account);

        if (account.IsMbox)
        {
            UpdateMboxStatus(item, account, "RO");
            item.IsUnread = false;
            return;
        }

        if (!File.Exists(item.FilePath))
        {
            return;
        }

        string curDir = GetCurDirectoryFor(item, account);

        EnsureDirectoryWithOwnership(curDir, account.MaildirPath);

        string fileName = Path.GetFileName(item.FilePath);
        string updatedFileName = AddFlagsToMaildirFileName(fileName, 'S');
        string destinationPath = Path.Combine(curDir, updatedFileName);

        if (!string.Equals(item.FilePath, destinationPath, StringComparison.Ordinal))
        {
            File.Move(item.FilePath, destinationPath, overwrite: true);
            ApplyOwnershipIfNeeded(destinationPath, account.MaildirPath);
            item.FilePath = destinationPath;
        }

        item.IsUnread = false;
    }

    /// <inheritdoc />
    public void MarkAsUnread(MailItem item, MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(account);

        if (account.IsMbox)
        {
            UpdateMboxStatus(item, account, "O");
            item.IsUnread = true;
            return;
        }

        if (!File.Exists(item.FilePath))
        {
            return;
        }

        string curDir = GetCurDirectoryFor(item, account);
        EnsureDirectoryWithOwnership(curDir, account.MaildirPath);

        string fileName = Path.GetFileName(item.FilePath);
        string updatedFileName = RemoveFlagsFromMaildirFileName(fileName, 'S');
        string destinationPath = Path.Combine(curDir, updatedFileName);

        if (!string.Equals(item.FilePath, destinationPath, StringComparison.Ordinal))
        {
            File.Move(item.FilePath, destinationPath, overwrite: true);
            ApplyOwnershipIfNeeded(destinationPath, account.MaildirPath);
            item.FilePath = destinationPath;
        }

        item.IsUnread = true;
    }

    /// <inheritdoc />
    public int MarkMultipleReadState(
        IReadOnlyList<MailItem> items,
        MailAccount account,
        bool isUnread,
        out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(account);

        errorMessage = null;
        if (items.Count == 0)
        {
            return 0;
        }

        int updatedCount = 0;
        if (account.IsMbox)
        {
            string statusValue = isUnread ? "O" : "RO";
            var groupedBySource = new Dictionary<string, List<MailItem>>(StringComparer.OrdinalIgnoreCase);

            foreach (MailItem item in items)
            {
                string sourceFile = !string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath)
                    ? item.FilePath
                    : account.MaildirPath;

                if (!groupedBySource.TryGetValue(sourceFile, out List<MailItem>? group))
                {
                    group = new List<MailItem>();
                    groupedBySource[sourceFile] = group;
                }

                group.Add(item);
            }

            foreach (KeyValuePair<string, List<MailItem>> entry in groupedBySource)
            {
                try
                {
                    List<string> chunks = MboxStore.ReadChunks(entry.Key);
                    bool changed = false;

                    foreach (MailItem item in entry.Value)
                    {
                        if (item.MboxIndex >= 0 && item.MboxIndex < chunks.Count)
                        {
                            chunks[item.MboxIndex] = MboxStore.SetStatus(chunks[item.MboxIndex], statusValue);
                            item.IsUnread = isUnread;
                            updatedCount++;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        MboxStore.WriteChunks(entry.Key, chunks);
                    }
                }
                catch (Exception ex)
                {
                    errorMessage ??= ex.Message;
                }
            }

            return updatedCount;
        }

        foreach (MailItem item in items)
        {
            try
            {
                if (isUnread)
                {
                    MarkAsUnread(item, account);
                }
                else
                {
                    MarkAsRead(item, account);
                }

                updatedCount++;
            }
            catch (Exception ex)
            {
                errorMessage ??= ex.Message;
            }
        }

        return updatedCount;
    }

    /// <inheritdoc />
    public void MarkAsReplied(MailItem item, MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(account);

        if (account.IsMbox)
        {
            item.IsReplied = true;
            return;
        }

        if (!File.Exists(item.FilePath))
        {
            return;
        }

        string curDir = GetCurDirectoryFor(item, account);

        EnsureDirectoryWithOwnership(curDir, account.MaildirPath);

        string fileName = Path.GetFileName(item.FilePath);
        string updatedFileName = AddFlagsToMaildirFileName(fileName, 'R', 'S');
        string destinationPath = Path.Combine(curDir, updatedFileName);

        if (!string.Equals(item.FilePath, destinationPath, StringComparison.Ordinal))
        {
            File.Move(item.FilePath, destinationPath, overwrite: true);
            ApplyOwnershipIfNeeded(destinationPath, account.MaildirPath);
            item.FilePath = destinationPath;
        }

        item.IsUnread = false;
        item.IsReplied = true;
    }

    /// <inheritdoc />
    public void MoveToTrash(MailItem item, MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(account);

        if (account.IsMbox)
        {
            string trashPath = GetTrashMboxPath(account);
            string sourceFile = !string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath)
                ? item.FilePath
                : account.MaildirPath;

            if (string.Equals(sourceFile, trashPath, StringComparison.OrdinalIgnoreCase))
            {
                // Permanent deletion from trash!
                List<string> chunks = MboxStore.ReadChunks(trashPath);
                if (item.MboxIndex >= 0 && item.MboxIndex < chunks.Count)
                {
                    chunks.RemoveAt(item.MboxIndex);
                    MboxStore.WriteChunks(trashPath, chunks);
                }
            }
            else
            {
                MoveMail(item, account, MailFolderInfo.TRASH_KEY, out _);
            }

            return;
        }

        string trashRoot = Path.Combine(account.MaildirPath, ".Trash");
        string? currentFolderRoot = Path.GetDirectoryName(Path.GetDirectoryName(item.FilePath));
        if (string.Equals(currentFolderRoot, trashRoot, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(item.FilePath);
            return;
        }

        string trashCur = Path.Combine(trashRoot, "cur");
        string trashNew = Path.Combine(trashRoot, "new");
        string trashTmp = Path.Combine(trashRoot, "tmp");

        EnsureDirectoryWithOwnership(trashRoot, account.MaildirPath);
        EnsureDirectoryWithOwnership(trashCur, account.MaildirPath);
        EnsureDirectoryWithOwnership(trashNew, account.MaildirPath);
        EnsureDirectoryWithOwnership(trashTmp, account.MaildirPath);

        string fileName = Path.GetFileName(item.FilePath);
        string updatedFileName = AddFlagsToMaildirFileName(fileName, 'S', 'T');
        string destinationPath = Path.Combine(trashCur, updatedFileName);

        File.Move(item.FilePath, destinationPath, overwrite: true);
        ApplyOwnershipIfNeeded(destinationPath, account.MaildirPath);
        item.FilePath = destinationPath;
    }

    /// <inheritdoc />
    public void SaveSentCopy(MimeMessage message, MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(account);

        if (account.IsMbox)
        {
            return;
        }

        string sentRoot = Path.Combine(account.MaildirPath, ".Sent");
        string sentCur = Path.Combine(sentRoot, "cur");
        string sentNew = Path.Combine(sentRoot, "new");
        string sentTmp = Path.Combine(sentRoot, "tmp");

        EnsureDirectoryWithOwnership(sentRoot, account.MaildirPath);
        EnsureDirectoryWithOwnership(sentCur, account.MaildirPath);
        EnsureDirectoryWithOwnership(sentNew, account.MaildirPath);
        EnsureDirectoryWithOwnership(sentTmp, account.MaildirPath);

        long unixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int pid = Environment.ProcessId;
        string hostName = Environment.MachineName;
        string uniquePart = Guid.NewGuid().ToString("N").Substring(0, 8);
        string fileName = $"{unixSeconds}.M{uniquePart}P{pid}.{hostName}:2,S";
        string destinationPath = Path.Combine(sentCur, fileName);

        using (FileStream stream = File.Create(destinationPath))
        {
            message.WriteTo(stream);
        }

        ApplyOwnershipIfNeeded(destinationPath, account.MaildirPath);
    }

    /// <summary>
    /// Loads all messages from an mbox file.
    /// </summary>
    /// <param name="filePath">The mbox file path.</param>
    /// <returns>The messages in spool order.</returns>
    private static IReadOnlyList<MailItem> LoadMboxFile(string filePath)
    {
        var items = new List<MailItem>();
        if (!File.Exists(filePath))
        {
            return items;
        }

        try
        {
            List<string> chunks = MboxStore.ReadChunks(filePath);
            for (int i = 0; i < chunks.Count; i++)
            {
                try
                {
                    MimeMessage message = MboxStore.ParseChunk(chunks[i]);
                    string status = message.Headers["Status"] ?? string.Empty;
                    bool isRead = status.Contains('R', StringComparison.OrdinalIgnoreCase);
                    string flags = isRead ? "S" : string.Empty;

                    MailItem item = BuildMailItem(message, filePath, isNewDirectory: false, isFromSentFolder: false, flags);
                    item.MboxIndex = i;
                    items.Add(item);
                }
                catch (Exception)
                {
                    // Skip unparsable spool entries so the rest of the mailbox still loads.
                }
            }
        }
        catch (Exception)
        {
            // If the file is inaccessible (e.g. sandbox or permission barrier), gracefully return empty items
        }

        return items;
    }

    /// <summary>
    /// Rewrites the Status header of one message inside an mbox file.
    /// </summary>
    /// <param name="item">The message to update.</param>
    /// <param name="account">The mbox account.</param>
    /// <param name="status">The new Status value.</param>
    private static void UpdateMboxStatus(MailItem item, MailAccount account, string status)
    {
        string targetFile = !string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath)
            ? item.FilePath
            : account.MaildirPath;

        List<string> chunks = MboxStore.ReadChunks(targetFile);
        if (item.MboxIndex < 0 || item.MboxIndex >= chunks.Count)
        {
            return;
        }

        chunks[item.MboxIndex] = MboxStore.SetStatus(chunks[item.MboxIndex], status);
        MboxStore.WriteChunks(targetFile, chunks);
    }

    /// <summary>
    /// Reads and parses all RFC 5322 email files in a Maildir subfolder.
    /// </summary>
    /// <param name="directoryPath">The directory path (new or cur) to scan.</param>
    /// <param name="isNewDirectory">True if this is the new/ directory where all messages are unread.</param>
    /// <param name="isFromSentFolder">True if this directory belongs to the .Sent folder.</param>
    /// <param name="targetList">The list to populate with parsed <see cref="MailItem"/> instances.</param>
    /// <param name="includeTrashed">True to include messages flagged T (needed when browsing the Trash folder).</param>
    private static void LoadDirectoryMessages(
        string directoryPath,
        bool isNewDirectory,
        bool isFromSentFolder,
        List<MailItem> targetList,
        bool includeTrashed = false)
    {
        if (!Directory.Exists(directoryPath))
        {
            return;
        }

        string[] files = Directory.GetFiles(directoryPath);
        foreach (string filePath in files)
        {
            string fileName = Path.GetFileName(filePath);
            if (fileName.StartsWith('.'))
            {
                continue;
            }

            string flags = ExtractMaildirFlags(fileName);
            if (!includeTrashed && flags.Contains('T', StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                MailItem? item = ParseMailFile(filePath, isNewDirectory, isFromSentFolder, flags);
                if (item is not null)
                {
                    targetList.Add(item);
                }
            }
            catch (Exception)
            {
                // Skip unreadable or corrupted mail files so the inbox still loads cleanly.
            }
        }
    }

    /// <summary>
    /// Parses a single RFC 5322 Maildir file using MimeKit.
    /// </summary>
    /// <param name="filePath">The full path to the email file.</param>
    /// <param name="isNewDirectory">Whether the file resides in new/.</param>
    /// <param name="isFromSentFolder">Whether the file resides in .Sent/.</param>
    /// <param name="flags">The extracted Maildir flags string after :2,.</param>
    /// <returns>The parsed <see cref="MailItem"/>.</returns>
    private static MailItem? ParseMailFile(
        string filePath,
        bool isNewDirectory,
        bool isFromSentFolder,
        string flags)
    {
        using FileStream stream = File.OpenRead(filePath);
        MimeMessage message = MimeMessage.Load(stream);
        return BuildMailItem(message, filePath, isNewDirectory, isFromSentFolder, flags);
    }

    /// <summary>
    /// Converts a parsed <see cref="MimeMessage"/> into a <see cref="MailItem"/>.
    /// </summary>
    /// <param name="message">The parsed MIME message.</param>
    /// <param name="filePath">The file the message was read from (Maildir file or mbox spool).</param>
    /// <param name="isNewDirectory">Whether the message is considered new (unread by definition).</param>
    /// <param name="isFromSentFolder">Whether the message originates from .Sent.</param>
    /// <param name="flags">The Maildir flag characters (S, R, ...); mbox Status is mapped onto these.</param>
    /// <returns>The constructed <see cref="MailItem"/>.</returns>
    internal static MailItem BuildMailItem(
        MimeMessage message,
        string filePath,
        bool isNewDirectory,
        bool isFromSentFolder,
        string flags)
    {
        string messageId = NormalizeMessageId(message.MessageId);
        if (string.IsNullOrEmpty(messageId))
        {
            messageId = $"local-{Path.GetFileName(filePath)}";
        }

        string? inReplyTo = NormalizeMessageId(message.InReplyTo);
        if (string.IsNullOrEmpty(inReplyTo))
        {
            inReplyTo = null;
        }

        var references = new List<string>();
        if (message.References is not null)
        {
            foreach (string refId in message.References)
            {
                string normalizedRef = NormalizeMessageId(refId);
                if (!string.IsNullOrEmpty(normalizedRef) && !references.Contains(normalizedRef, StringComparer.OrdinalIgnoreCase))
                {
                    references.Add(normalizedRef);
                }
            }
        }

        string subject = string.IsNullOrWhiteSpace(message.Subject) ? "(No Subject)" : message.Subject.Trim();

        MailboxAddress? senderBox = message.From.Mailboxes.FirstOrDefault() ?? message.Sender;
        string fromDisplay = senderBox is not null
            ? (!string.IsNullOrWhiteSpace(senderBox.Name) ? senderBox.Name.Trim() : senderBox.Address)
            : message.From.ToString();
        if (string.IsNullOrWhiteSpace(fromDisplay))
        {
            fromDisplay = "(Unknown Sender)";
        }

        string fromFull = message.From.Count > 0 ? message.From.ToString() : fromDisplay;

        MailboxAddress? replyBox = message.ReplyTo.Mailboxes.FirstOrDefault() ?? senderBox;
        string replyToAddress = replyBox is not null ? replyBox.Address : fromFull;

        string toFull = message.To.Count > 0 ? message.To.ToString() : string.Empty;
        string ccFull = message.Cc.Count > 0 ? message.Cc.ToString() : string.Empty;

        DateTimeOffset date = message.Date != DateTimeOffset.MinValue
            ? message.Date.ToLocalTime()
            : new DateTimeOffset(File.GetLastWriteTime(filePath));

        bool isUnread = !isFromSentFolder && (isNewDirectory || !flags.Contains('S', StringComparison.Ordinal));
        bool isReplied = flags.Contains('R', StringComparison.Ordinal);

        string bodyText = ExtractReadableBody(message);
        IReadOnlyList<MailAttachmentInfo> attachments = ExtractAttachments(message);

        return new MailItem(
            filePath,
            messageId,
            inReplyTo,
            references,
            subject,
            fromDisplay,
            fromFull,
            replyToAddress,
            toFull,
            ccFull,
            date,
            isUnread,
            isReplied,
            isFromSentFolder,
            bodyText,
            attachments);
    }

    /// <summary>
    /// Extracts the plain-text body from a <see cref="MimeMessage"/>, converting HTML to plain text if necessary.
    /// </summary>
    /// <param name="message">The parsed MIME message.</param>
    /// <returns>The readable plain-text body string.</returns>
    private static string ExtractReadableBody(MimeMessage message)
    {
        string? textBody = message.TextBody;
        if (!string.IsNullOrWhiteSpace(textBody))
        {
            return textBody.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
        }

        string? htmlBody = message.HtmlBody;
        if (!string.IsNullOrWhiteSpace(htmlBody))
        {
            return HtmlTextConverter.ConvertToPlainText(htmlBody);
        }

        foreach (MimeEntity bodyPart in message.BodyParts)
        {
            if (bodyPart is TextPart textPart && !textPart.IsAttachment)
            {
                string raw = textPart.Text ?? string.Empty;
                if (textPart.IsHtml)
                {
                    return HtmlTextConverter.ConvertToPlainText(raw);
                }

                return raw.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
            }
        }

        return "(Empty message body)";
    }

    /// <summary>
    /// Extracts all attachments from a <see cref="MimeMessage"/> into memory for viewing or saving.
    /// </summary>
    /// <param name="message">The parsed MIME message.</param>
    /// <returns>A list of <see cref="MailAttachmentInfo"/> objects.</returns>
    private static IReadOnlyList<MailAttachmentInfo> ExtractAttachments(MimeMessage message)
    {
        var list = new List<MailAttachmentInfo>();
        int index = 1;

        foreach (MimeEntity attachment in message.Attachments)
        {
            string rawName = attachment.ContentDisposition?.FileName
                ?? attachment.ContentType?.Name
                ?? $"attachment-{index}";

            string safeName = Path.GetFileName(rawName.Trim());
            if (string.IsNullOrWhiteSpace(safeName))
            {
                safeName = $"attachment-{index}";
            }

            string contentType = attachment.ContentType?.MimeType ?? "application/octet-stream";

            using var memory = new MemoryStream();
            if (attachment is MimePart mimePart && mimePart.Content is not null)
            {
                mimePart.Content.DecodeTo(memory);
            }
            else
            {
                attachment.WriteTo(memory);
            }

            byte[] bytes = memory.ToArray();
            list.Add(new MailAttachmentInfo(safeName, contentType, bytes.LongLength, bytes));
            index++;
        }

        return list;
    }

    /// <summary>
    /// Normalizes an RFC 5322 Message-ID by trimming angle brackets and whitespace.
    /// </summary>
    /// <param name="rawId">The raw Message-ID string.</param>
    /// <returns>The normalized Message-ID.</returns>
    private static string NormalizeMessageId(string? rawId)
    {
        if (string.IsNullOrWhiteSpace(rawId))
        {
            return string.Empty;
        }

        return rawId.Trim().Trim('<', '>').Trim();
    }

    /// <summary>
    /// Extracts the flag characters following ':2,' in a Maildir filename.
    /// </summary>
    /// <param name="fileName">The Maildir filename.</param>
    /// <returns>The flag characters, or an empty string if none are present.</returns>
    private static string ExtractMaildirFlags(string fileName)
    {
        int markerIndex = fileName.LastIndexOf(":2,", StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            return string.Empty;
        }

        return fileName.Substring(markerIndex + 3);
    }

    /// <summary>
    /// Adds one or more Maildir flag characters to a filename while keeping flags sorted alphabetically per Maildir spec.
    /// </summary>
    /// <param name="fileName">The original Maildir filename.</param>
    /// <param name="flagsToAdd">The flag characters to add (e.g., 'S', 'R', 'T').</param>
    /// <returns>The updated Maildir filename with ':2,&lt;sorted_flags&gt;'.</returns>
    private static string AddFlagsToMaildirFileName(string fileName, params char[] flagsToAdd)
    {
        int markerIndex = fileName.LastIndexOf(":2,", StringComparison.Ordinal);
        string baseName = markerIndex >= 0 ? fileName.Substring(0, markerIndex) : fileName;
        string existingFlags = markerIndex >= 0 ? fileName.Substring(markerIndex + 3) : string.Empty;

        var flagSet = new SortedSet<char>(existingFlags);
        foreach (char flag in flagsToAdd)
        {
            flagSet.Add(flag);
        }

        string mergedFlags = new string(flagSet.ToArray());
        return $"{baseName}:2,{mergedFlags}";
    }

    /// <summary>
    /// Removes the specified Maildir flag characters from a Maildir filename while preserving remaining flags.
    /// </summary>
    /// <param name="fileName">The original Maildir filename.</param>
    /// <param name="flagsToRemove">The flag characters to remove (e.g. 'S').</param>
    /// <returns>The updated Maildir filename.</returns>
    private static string RemoveFlagsFromMaildirFileName(string fileName, params char[] flagsToRemove)
    {
        int markerIndex = fileName.LastIndexOf(":2,", StringComparison.Ordinal);
        string baseName = markerIndex >= 0 ? fileName.Substring(0, markerIndex) : fileName;
        string existingFlags = markerIndex >= 0 ? fileName.Substring(markerIndex + 3) : string.Empty;

        var flagSet = new SortedSet<char>(existingFlags);
        foreach (char flag in flagsToRemove)
        {
            flagSet.Remove(flag);
        }

        string mergedFlags = new string(flagSet.ToArray());
        return $"{baseName}:2,{mergedFlags}";
    }

    /// <summary>
    /// Ensures a directory exists and sets vmail ownership if inside /var/mail/vhosts.
    /// </summary>
    /// <param name="directoryPath">The directory path to create if missing.</param>
    /// <param name="maildirRootPath">The root Maildir path used to determine whether vmail ownership applies.</param>
    private void EnsureDirectoryWithOwnership(string directoryPath, string maildirRootPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            Directory.CreateDirectory(directoryPath);
            ApplyOwnershipIfNeeded(directoryPath, maildirRootPath);
        }
    }

    /// <summary>
    /// Applies vmail:vmail ownership when modifying files inside virtual host Maildirs as root.
    /// Uses configured UID/GID if non-negative, otherwise auto-detects the 'vmail' user from /etc/passwd.
    /// </summary>
    /// <param name="targetPath">The file or directory path to chown.</param>
    /// <param name="maildirRootPath">The account's Maildir root path.</param>
    private void ApplyOwnershipIfNeeded(string targetPath, string maildirRootPath)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            return;
        }

        if (!maildirRootPath.StartsWith(_config.VhostsRootPath, StringComparison.Ordinal))
        {
            return;
        }

        int uid = _config.VmailUid;
        int gid = _config.VmailGid;

        if (uid < 0 || gid < 0)
        {
            (int Uid, int Gid)? detected = DetectedVmailIds.Value;
            if (detected is null)
            {
                return;
            }

            uid = detected.Value.Uid;
            gid = detected.Value.Gid;
        }

        try
        {
            _ = Chown(targetPath, (uint)uid, (uint)gid);
        }
        catch (Exception)
        {
            // Ignore chown failures when not running as root.
        }
    }

    /// <summary>
    /// Parses /etc/passwd to resolve the numeric UID and GID of the 'vmail' system user, if present.
    /// </summary>
    /// <returns>The (UID, GID) tuple if found; otherwise null.</returns>
    private static (int Uid, int Gid)? DetectVmailFromPasswd()
    {
        try
        {
            if (!File.Exists("/etc/passwd"))
            {
                return null;
            }

            foreach (string line in File.ReadLines("/etc/passwd"))
            {
                if (!line.StartsWith("vmail:", StringComparison.Ordinal))
                {
                    continue;
                }

                string[] parts = line.Split(':');
                if (parts.Length >= 4
                    && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid)
                    && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int gid))
                {
                    return (uid, gid);
                }
            }
        }
        catch (Exception)
        {
            // Ignore /etc/passwd read errors.
        }

        return null;
    }

    /// <summary>
    /// Returns the app data directory for mbox trash and custom folders (~/.nightpost).
    /// </summary>
    private static string GetUserAppDataDir(string userHome)
    {
        return Path.Combine(userHome, ".nightpost");
    }

    /// <summary>
    /// Gets the path to the mbox Trash file.
    /// </summary>
    private static string GetTrashMboxPath(MailAccount account)
    {
        return Path.Combine(GetUserAppDataDir(account.UserHome), "trash.mbox");
    }

    /// <summary>
    /// Gets the path to the mbox custom folders directory.
    /// </summary>
    private static string GetCustomFoldersDir(MailAccount account)
    {
        return Path.Combine(GetUserAppDataDir(account.UserHome), "folders");
    }

    [DllImport("libc", EntryPoint = "chown", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int Chown(string path, uint owner, uint group);
}
