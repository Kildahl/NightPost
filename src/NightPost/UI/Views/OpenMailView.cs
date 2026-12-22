using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

using NightPost.Models;

namespace NightPost.UI.Views;

/// <summary>
/// Renders the full email message reader view with headers, attachment saving, and scrollable body text.
/// </summary>
public sealed class OpenMailView
{
    private MailItem? _currentMail;
    private List<string> _wrappedLines = new List<string>();
    private int _lastWrapWidth;
    private int _scrollOffset;
    private bool _isPromptingAttachmentSave;
    private string _saveDirectoryInput = string.Empty;
    private IReadOnlyList<int>? _selectedAttachmentIndices;

    /// <summary>
    /// Gets the currently opened <see cref="MailItem"/>.
    /// </summary>
    public MailItem? CurrentMail => _currentMail;

    /// <summary>
    /// Gets a value indicating whether the user is currently typing a directory path to save attachments.
    /// </summary>
    public bool IsPromptingAttachmentSave => _isPromptingAttachmentSave;

    /// <summary>
    /// Gets the current directory path input string for saving attachments.
    /// </summary>
    public string SaveDirectoryInput => _saveDirectoryInput;

    /// <summary>
    /// Loads a <see cref="MailItem"/> into the reader view and resets the scroll offset.
    /// </summary>
    /// <param name="mail">The mail item to display.</param>
    public void Open(MailItem mail)
    {
        ArgumentNullException.ThrowIfNull(mail);

        _currentMail = mail;
        _scrollOffset = 0;
        _lastWrapWidth = 0;
        _wrappedLines.Clear();
        _isPromptingAttachmentSave = false;
        _saveDirectoryInput = string.Empty;
        _selectedAttachmentIndices = null;
    }

    /// <summary>
    /// Starts the status-bar prompt to save all attachments to a target directory.
    /// </summary>
    /// <param name="defaultDirectory">The default save directory.</param>
    public void BeginAttachmentSavePrompt(string defaultDirectory)
    {
        BeginAttachmentSavePrompt(defaultDirectory, selectedAttachmentIndices: null);
    }

    /// <summary>
    /// Starts the status-bar prompt to save the specified attachment indices (or all if null) to a target directory.
    /// </summary>
    /// <param name="defaultDirectory">The default save directory.</param>
    /// <param name="selectedAttachmentIndices">Zero-based attachment indices to save, or null to save all.</param>
    public void BeginAttachmentSavePrompt(string defaultDirectory, IReadOnlyList<int>? selectedAttachmentIndices)
    {
        ArgumentNullException.ThrowIfNull(defaultDirectory);

        if (_currentMail is null || _currentMail.Attachments.Count == 0)
        {
            return;
        }

        _isPromptingAttachmentSave = true;
        _saveDirectoryInput = defaultDirectory;
        _selectedAttachmentIndices = selectedAttachmentIndices;
    }

    /// <summary>
    /// Cancels the attachment save prompt.
    /// </summary>
    public void CancelAttachmentSavePrompt()
    {
        _isPromptingAttachmentSave = false;
        _saveDirectoryInput = string.Empty;
        _selectedAttachmentIndices = null;
    }

    /// <summary>
    /// Handles key presses while the attachment save path prompt is active.
    /// </summary>
    /// <param name="keyInfo">The console key pressed.</param>
    /// <param name="statusMessage">Outputs the result message when Enter is pressed.</param>
    /// <returns>True if the prompt remains active or completed; false if it was cancelled.</returns>
    public bool HandleAttachmentSaveKey(ConsoleKeyInfo keyInfo, out string? statusMessage)
    {
        statusMessage = null;

        if (keyInfo.Key == ConsoleKey.Escape)
        {
            CancelAttachmentSavePrompt();
            statusMessage = "Attachment save cancelled.";
            return false;
        }

        if (keyInfo.Key == ConsoleKey.Enter)
        {
            string targetDir = _saveDirectoryInput.Trim();
            IReadOnlyList<int>? indicesToSave = _selectedAttachmentIndices;
            CancelAttachmentSavePrompt();
            statusMessage = SaveAttachmentsToDirectory(targetDir, indicesToSave);
            return false;
        }

        if (keyInfo.Key == ConsoleKey.Backspace)
        {
            if (_saveDirectoryInput.Length > 0)
            {
                _saveDirectoryInput = _saveDirectoryInput.Substring(0, _saveDirectoryInput.Length - 1);
            }

            return true;
        }

        if (!char.IsControl(keyInfo.KeyChar))
        {
            _saveDirectoryInput += keyInfo.KeyChar;
        }

        return true;
    }

    /// <summary>
    /// Scrolls the message body vertically by the specified number of lines.
    /// </summary>
    /// <param name="deltaLines">The signed line offset.</param>
    public void Scroll(int deltaLines)
    {
        int maxScroll = Math.Max(0, _wrappedLines.Count - 3);
        _scrollOffset = Math.Clamp(_scrollOffset + deltaLines, 0, maxScroll);
    }

    /// <summary>
    /// Scrolls to the very top of the message body.
    /// </summary>
    public void ScrollToTop()
    {
        _scrollOffset = 0;
    }

    /// <summary>
    /// Scrolls to the bottom of the message body.
    /// </summary>
    /// <param name="viewportHeight">The height of the body viewport.</param>
    public void ScrollToBottom(int viewportHeight)
    {
        _scrollOffset = Math.Max(0, _wrappedLines.Count - Math.Max(1, viewportHeight));
    }

    /// <summary>
    /// Renders the open email reader view into the screen buffer.
    /// </summary>
    /// <param name="buffer">The target screen buffer.</param>
    /// <param name="theme">The active color theme.</param>
    /// <param name="account">The active mail account.</param>
    public void Render(AnsiScreenBuffer buffer, ColorTheme theme, MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(account);

        if (_currentMail is null)
        {
            return;
        }

        int width = buffer.Width;
        int height = buffer.Height;

        // Top bar (row 0)
        buffer.FillRect(0, 0, width, 1, ' ', theme.HeaderForeground, theme.HeaderBackground, bold: true);
        TopBarHelper.WriteBrandTitle(buffer, theme, $" // MESSAGE #{_currentMail.SequentialId} — {account.EmailAddress}", width);

        // Header panel rows
        bool hasCc = !string.IsNullOrWhiteSpace(_currentMail.CcFull);
        bool hasAttachments = _currentMail.Attachments.Count > 0;
        int headerRows = 4 + (hasCc ? 1 : 0) + (hasAttachments ? 1 : 0);
        int headerBoxHeight = headerRows + 2;

        buffer.FillRect(0, 1, width, headerBoxHeight, ' ', theme.ReadForeground, theme.HeaderBackground);
        buffer.DrawBox(0, 1, width, headerBoxHeight, theme.BorderColor, theme.HeaderBackground, "Mail Headers", theme.AccentColor);

        int currentRow = 2;
        int valueWidth = Math.Max(10, width - 16);

        DrawHeaderField(buffer, theme, currentRow++, "From   :", _currentMail.FromFull, theme.UnreadForeground, valueWidth);
        DrawHeaderField(buffer, theme, currentRow++, "To     :", _currentMail.ToFull, theme.ReadForeground, valueWidth);

        if (hasCc)
        {
            DrawHeaderField(buffer, theme, currentRow++, "Cc     :", _currentMail.CcFull, theme.ReadForeground, valueWidth);
        }

        string dateStr = _currentMail.Date.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
        DrawHeaderField(buffer, theme, currentRow++, "Date   :", dateStr, theme.MutedForeground, valueWidth);
        DrawHeaderField(buffer, theme, currentRow++, "Subject:", _currentMail.Subject, theme.HeaderForeground, valueWidth, boldValue: true);

        if (hasAttachments)
        {
            var attParts = new List<string>(_currentMail.Attachments.Count);
            foreach (MailAttachmentInfo att in _currentMail.Attachments)
            {
                double kb = Math.Max(0.1, att.SizeBytes / 1024.0);
                attParts.Add($"{att.FileName} ({kb:0.0} KB)");
            }

            string attSummary = string.Join(", ", attParts) + "  [Press 's' to save]";
            DrawHeaderField(buffer, theme, currentRow, "Attach :", attSummary, theme.ThreadBranchColor, valueWidth, boldValue: true);
        }

        // Body viewport
        int bodyStartY = 1 + headerBoxHeight;
        int bodyHeight = Math.Max(1, height - bodyStartY - 1);
        int wrapWidth = Math.Max(20, width - 4);

        if (_lastWrapWidth != wrapWidth || _wrappedLines.Count == 0)
        {
            _wrappedLines = WrapBodyText(_currentMail.BodyText, wrapWidth);
            _lastWrapWidth = wrapWidth;
        }

        int maxScroll = Math.Max(0, _wrappedLines.Count - bodyHeight);
        _scrollOffset = Math.Clamp(_scrollOffset, 0, maxScroll);

        for (int i = 0; i < bodyHeight; i++)
        {
            int lineIdx = _scrollOffset + i;
            if (lineIdx >= _wrappedLines.Count)
            {
                break;
            }

            string line = _wrappedLines[lineIdx];
            bool isQuote = line.TrimStart().StartsWith('>');
            string lineFg = isQuote ? theme.MutedForeground : theme.StatusBarForeground;

            buffer.WriteText(2, bodyStartY + i, line, lineFg, theme.Background, bold: false, wrapWidth);
        }

        // Scroll indicator on right border if content exceeds viewport
        if (_wrappedLines.Count > bodyHeight)
        {
            int pct = (int)Math.Round(100.0 * (_scrollOffset + bodyHeight) / _wrappedLines.Count);
            pct = Math.Clamp(pct, 0, 100);
            string scrollBadge = $" [{_scrollOffset + 1}-{Math.Min(_wrappedLines.Count, _scrollOffset + bodyHeight)}/{_wrappedLines.Count} ({pct}%)] ";
            buffer.WriteText(Math.Max(2, width - scrollBadge.Length - 2), 1, scrollBadge, theme.AccentColor, theme.HeaderBackground, bold: true);
        }
    }

    /// <summary>
    /// Draws a single labeled header line inside the open mail header box.
    /// </summary>
    private static void DrawHeaderField(
        AnsiScreenBuffer buffer,
        ColorTheme theme,
        int row,
        string label,
        string value,
        string valueColor,
        int maxValueWidth,
        bool boldValue = false)
    {
        buffer.WriteText(2, row, label, theme.AccentColor, theme.HeaderBackground, bold: true);
        string truncated = ColorUtils.Truncate(value, maxValueWidth);
        buffer.WriteText(11, row, truncated, valueColor, theme.HeaderBackground, bold: boldValue, maxValueWidth);
    }

    /// <summary>
    /// Saves the selected attachments (or all attachments when <paramref name="selectedIndices"/> is null)
    /// on the current mail to the specified target directory.
    /// </summary>
    private string SaveAttachmentsToDirectory(string directoryPath, IReadOnlyList<int>? selectedIndices)
    {
        if (_currentMail is null || _currentMail.Attachments.Count == 0)
        {
            return "No attachments to save.";
        }

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return "Invalid target directory.";
        }

        try
        {
            if (!Directory.Exists(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            int savedCount = 0;
            if (selectedIndices is not null)
            {
                foreach (int idx in selectedIndices)
                {
                    if (idx >= 0 && idx < _currentMail.Attachments.Count)
                    {
                        MailAttachmentInfo att = _currentMail.Attachments[idx];
                        File.WriteAllBytes(Path.Combine(directoryPath, att.FileName), att.Content);
                        savedCount++;
                    }
                }
            }
            else
            {
                foreach (MailAttachmentInfo att in _currentMail.Attachments)
                {
                    File.WriteAllBytes(Path.Combine(directoryPath, att.FileName), att.Content);
                    savedCount++;
                }
            }

            return $"Saved {savedCount} attachment(s) to {directoryPath}";
        }
        catch (Exception ex)
        {
            return $"Failed to save attachments: {ex.Message}";
        }
    }

    /// <summary>
    /// Word-wraps multi-line body text to fit comfortably within the terminal visual width.
    /// </summary>
    /// <param name="text">The raw body text.</param>
    /// <param name="maxWidth">The maximum visual width in columns per line.</param>
    /// <returns>The list of wrapped lines.</returns>
    private static List<string> WrapBodyText(string text, int maxWidth)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            result.Add(string.Empty);
            return result;
        }

        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ");
        string[] rawLines = normalized.Split('\n');
        Span<char> runeChars = stackalloc char[2];

        foreach (string rawLine in rawLines)
        {
            string sanitized = ColorUtils.SanitizeSingleLine(rawLine);
            if (ColorUtils.GetVisualWidth(sanitized) <= maxWidth)
            {
                result.Add(sanitized);
                continue;
            }

            var currentLine = new StringBuilder(maxWidth);
            int currentVisualWidth = 0;

            foreach (Rune rune in sanitized.EnumerateRunes())
            {
                int runeWidth = ColorUtils.GetRuneWidth(rune);
                if (runeWidth <= 0)
                {
                    continue;
                }

                if (currentVisualWidth + runeWidth > maxWidth && currentLine.Length > 0)
                {
                    result.Add(currentLine.ToString());
                    currentLine.Clear();
                    currentVisualWidth = 0;
                }

                int written = rune.EncodeToUtf16(runeChars);
                currentLine.Append(runeChars.Slice(0, written));
                currentVisualWidth += runeWidth;
            }

            if (currentLine.Length > 0)
            {
                result.Add(currentLine.ToString());
            }
        }

        return result;
    }
}
