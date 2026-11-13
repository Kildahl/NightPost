using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using NightPost.Models;

namespace NightPost.UI.Views;

/// <summary>
/// Renders and handles keyboard interaction for the main threaded Inbox list view.
/// </summary>
public sealed class InboxView
{
    private int _selectedIndex;
    private int _scrollOffset;
    private string _idInputBuffer = string.Empty;
    private bool _isEnteringId;

    /// <summary>
    /// Gets a value indicating whether the user is currently typing a numeric ID in the status bar prompt.
    /// </summary>
    public bool IsEnteringId => _isEnteringId;

    /// <summary>
    /// Gets the current numeric ID input buffer string.
    /// </summary>
    public string IdInputBuffer => _idInputBuffer;

    /// <summary>
    /// Gets or sets the 0-based index of the currently highlighted mail item.
    /// </summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set => _selectedIndex = Math.Max(0, value);
    }

    /// <summary>
    /// Clamps the selection index to fit within the given mail item list.
    /// </summary>
    /// <param name="count">The number of items in the inbox list.</param>
    public void ClampSelection(int count)
    {
        if (count <= 0)
        {
            _selectedIndex = 0;
            _scrollOffset = 0;
            return;
        }

        if (_selectedIndex >= count)
        {
            _selectedIndex = count - 1;
        }

        if (_selectedIndex < 0)
        {
            _selectedIndex = 0;
        }
    }

    /// <summary>
    /// Resets the ID jump input buffer.
    /// </summary>
    public void ClearIdPrompt()
    {
        _isEnteringId = false;
        _idInputBuffer = string.Empty;
    }

    /// <summary>
    /// Appends a digit to the ID jump prompt buffer.
    /// </summary>
    /// <param name="digit">The numeric character ('0'-'9').</param>
    public void AppendIdDigit(char digit)
    {
        if (!_isEnteringId)
        {
            _isEnteringId = true;
            _idInputBuffer = string.Empty;
        }

        if (_idInputBuffer.Length < 6)
        {
            _idInputBuffer += digit;
        }
    }

    /// <summary>
    /// Removes the last character from the ID jump prompt buffer.
    /// </summary>
    public void BackspaceIdDigit()
    {
        if (!_isEnteringId || _idInputBuffer.Length == 0)
        {
            ClearIdPrompt();
            return;
        }

        _idInputBuffer = _idInputBuffer.Substring(0, _idInputBuffer.Length - 1);
        if (_idInputBuffer.Length == 0)
        {
            _isEnteringId = false;
        }
    }

    /// <summary>
    /// Attempts to commit the entered ID and jump the selection highlight to the matching row.
    /// </summary>
    /// <param name="items">The current list of inbox items.</param>
    /// <param name="statusMessage">Outputs a feedback message if the ID is out of range.</param>
    /// <returns>True if the selection was moved to the target ID; otherwise false.</returns>
    public bool TryCommitIdJump(IReadOnlyList<MailItem> items, out string? statusMessage)
    {
        ArgumentNullException.ThrowIfNull(items);

        string raw = _idInputBuffer;
        ClearIdPrompt();

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int targetId)
            || targetId < 1
            || targetId > items.Count)
        {
            statusMessage = $"ID #{raw} not found (valid range: 1..{items.Count}).";
            return false;
        }

        _selectedIndex = targetId - 1;
        statusMessage = $"Selected mail #{targetId}. Press Enter to open.";
        return true;
    }

    /// <summary>
    /// Moves the selection up or down by the specified delta.
    /// </summary>
    /// <param name="delta">The signed row offset.</param>
    /// <param name="itemCount">The total number of items.</param>
    public void MoveSelection(int delta, int itemCount)
    {
        if (itemCount <= 0)
        {
            _selectedIndex = 0;
            return;
        }

        _selectedIndex = Math.Clamp(_selectedIndex + delta, 0, itemCount - 1);
    }

    /// <summary>
    /// Builds a single-line body preview, skipping quoted lines and collapsing whitespace.
    /// </summary>
    /// <param name="bodyText">The full plain-text body.</param>
    /// <param name="maxChars">The maximum number of characters needed.</param>
    /// <returns>The flattened preview text (possibly empty).</returns>
    private static string GetPreviewText(string bodyText, int maxChars)
    {
        var sb = new System.Text.StringBuilder(maxChars + 16);
        int scanned = 0;

        foreach (string rawLine in bodyText.Split('\n'))
        {
            scanned += rawLine.Length;
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('>'))
            {
                if (scanned > 4000)
                {
                    break;
                }

                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(" ⏎ ");
            }

            sb.Append(line);
            if (sb.Length >= maxChars || scanned > 4000)
            {
                break;
            }
        }

        return ColorUtils.SanitizeSingleLine(sb.ToString());
    }

    /// <summary>
    /// Draws preview text in a toned-down color whose last characters fade into the row background.
    /// </summary>
    /// <param name="buffer">The target screen buffer.</param>
    /// <param name="x">The starting column.</param>
    /// <param name="y">The row.</param>
    /// <param name="text">The preview text.</param>
    /// <param name="width">The available cell width.</param>
    /// <param name="baseColor">The unfaded preview color.</param>
    /// <param name="backgroundHex">The row background color.</param>
    private static void DrawFadingPreview(
        AnsiScreenBuffer buffer,
        int x,
        int y,
        string text,
        int width,
        string baseColor,
        string backgroundHex)
    {
        if (string.IsNullOrEmpty(text) || width <= 0)
        {
            return;
        }

        int fadeLength = Math.Min(10, width);
        int fadeStart = width - fadeLength;
        int curX = x;

        foreach (Rune rune in text.EnumerateRunes())
        {
            int colOffset = curX - x;
            if (colOffset >= width)
            {
                break;
            }

            int runeWidth = ColorUtils.GetRuneWidth(rune);
            if (runeWidth <= 0)
            {
                continue;
            }

            if (colOffset + runeWidth > width)
            {
                break;
            }

            string color = baseColor;
            if (colOffset >= fadeStart)
            {
                double t = (colOffset - fadeStart + 1) / (double)(fadeLength + 1);
                color = ColorUtils.Blend(baseColor, backgroundHex, t);
            }

            buffer.WriteText(curX, y, rune.ToString(), color, backgroundHex, bold: false, runeWidth);
            curX += runeWidth;
        }
    }

    /// <summary>
    /// Renders the Inbox view into the provided <see cref="AnsiScreenBuffer"/>.
    /// </summary>
    /// <param name="buffer">The target screen buffer.</param>
    /// <param name="theme">The active color theme.</param>
    /// <param name="account">The active mail account.</param>
    /// <param name="items">The threaded list of inbox items.</param>
    /// <param name="folderName">The display name of the folder being shown (upper-cased in the title bar).</param>
    public void Render(
        AnsiScreenBuffer buffer,
        ColorTheme theme,
        MailAccount account,
        IReadOnlyList<MailItem> items,
        string folderName = "Inbox")
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(items);

        int width = buffer.Width;
        int height = buffer.Height;

        // Top title bar (row 0)
        buffer.FillRect(0, 0, width, 1, ' ', theme.HeaderForeground, theme.HeaderBackground, bold: true);
        int unreadCount = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].IsUnread)
            {
                unreadCount++;
            }
        }

        string titleLeft = $" ◈ NIGHTPOST // {folderName.ToUpperInvariant()} — {account.EmailAddress}";
        string titleRight = $"Total: {items.Count}  Unread: {unreadCount} ";
        buffer.WriteText(0, 0, titleLeft, theme.HeaderForeground, theme.HeaderBackground, bold: true);
        if (width > titleLeft.Length + titleRight.Length + 2)
        {
            buffer.WriteText(width - titleRight.Length, 0, titleRight, theme.UnreadForeground, theme.HeaderBackground, bold: true);
        }

        // Column layout calculation
        int idColWidth = 6;
        int dateColWidth = 17;
        int fromColWidth = Math.Clamp(width / 4, 18, 28);
        int subjectColWidth = Math.Max(16, width - idColWidth - fromColWidth - dateColWidth - 6);

        int idColX = 1;
        int subjectColX = idColX + idColWidth + 1;
        int fromColX = subjectColX + subjectColWidth + 2;
        int dateColX = width - dateColWidth - 1;

        // Table header row (row 1)
        buffer.FillRect(0, 1, width, 1, ' ', theme.AccentColor, theme.HeaderBackground, bold: true);
        buffer.WriteText(idColX, 1, "ID", theme.AccentColor, theme.HeaderBackground, bold: true, idColWidth);
        buffer.WriteText(subjectColX, 1, "SUBJECT (THREADED)", theme.AccentColor, theme.HeaderBackground, bold: true, subjectColWidth);
        buffer.WriteText(fromColX, 1, "FROM", theme.AccentColor, theme.HeaderBackground, bold: true, fromColWidth);
        buffer.WriteText(dateColX, 1, "DATE", theme.AccentColor, theme.HeaderBackground, bold: true, dateColWidth);

        // Separator line (row 2)
        buffer.FillRect(0, 2, width, 1, '─', theme.BorderColor, theme.Background);

        int listStartY = 3;
        int listHeight = Math.Max(1, height - 4);

        ClampSelection(items.Count);

        if (_selectedIndex < _scrollOffset)
        {
            _scrollOffset = _selectedIndex;
        }
        else if (_selectedIndex >= _scrollOffset + listHeight)
        {
            _scrollOffset = _selectedIndex - listHeight + 1;
        }

        _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, items.Count - listHeight));

        if (items.Count == 0)
        {
            string emptyMsg = "This folder is empty. Press 'n' to compose a new email or 'a' to switch accounts.";
            int msgX = Math.Max(2, (width - emptyMsg.Length) / 2);
            int msgY = listStartY + (listHeight / 2);
            buffer.WriteText(msgX, msgY, emptyMsg, theme.MutedForeground, theme.Background);
            return;
        }

        for (int rowOffset = 0; rowOffset < listHeight; rowOffset++)
        {
            int itemIdx = _scrollOffset + rowOffset;
            if (itemIdx >= items.Count)
            {
                break;
            }

            int screenY = listStartY + rowOffset;
            MailItem item = items[itemIdx];
            bool isSelected = itemIdx == _selectedIndex;

            string rowBg = isSelected ? theme.SelectionBackground : theme.Background;
            string primaryFg = isSelected
                ? theme.SelectionForeground
                : (item.IsUnread ? theme.UnreadForeground : theme.ReadForeground);
            string idFg = isSelected ? theme.SelectionForeground : theme.AccentColor;
            string branchFg = isSelected ? theme.SelectionForeground : theme.ThreadBranchColor;
            string dateFg = isSelected ? theme.SelectionForeground : theme.MutedForeground;
            bool rowBold = isSelected || item.IsUnread;

            buffer.FillRect(0, screenY, width, 1, ' ', primaryFg, rowBg, rowBold);

            // ID Column
            string idText = item.SequentialId.ToString(CultureInfo.InvariantCulture).PadLeft(4) + " ";
            buffer.WriteText(idColX, screenY, idText, idFg, rowBg, bold: true, idColWidth);

            // Subject Column with Thread Prefix and Status Badges
            int curSubjX = subjectColX;
            int remainingSubjWidth = subjectColWidth;

            if (!string.IsNullOrEmpty(item.ThreadPrefix) && remainingSubjWidth > 2)
            {
                string prefix = ColorUtils.Truncate(item.ThreadPrefix, remainingSubjWidth / 2);
                buffer.WriteText(curSubjX, screenY, prefix, branchFg, rowBg, bold: false, remainingSubjWidth);
                int prefixWidth = ColorUtils.GetVisualWidth(prefix);
                curSubjX += prefixWidth;
                remainingSubjWidth -= prefixWidth;
            }

            string badge = item.IsFromSentFolder
                ? "[Sent] "
                : (item.IsUnread ? "● " : (item.IsReplied ? "↩ " : string.Empty));

            if (!string.IsNullOrEmpty(badge) && remainingSubjWidth > badge.Length)
            {
                string badgeFg = isSelected
                    ? theme.SelectionForeground
                    : (item.IsUnread ? theme.UnreadForeground : theme.AccentColor);
                buffer.WriteText(curSubjX, screenY, badge, badgeFg, rowBg, bold: true, remainingSubjWidth);
                int badgeWidth = ColorUtils.GetVisualWidth(badge);
                curSubjX += badgeWidth;
                remainingSubjWidth -= badgeWidth;
            }

            if (remainingSubjWidth > 0)
            {
                string truncatedSubj = ColorUtils.Truncate(item.Subject, remainingSubjWidth);
                buffer.WriteText(curSubjX, screenY, truncatedSubj, primaryFg, rowBg, rowBold, remainingSubjWidth);

                int subjVisualWidth = ColorUtils.GetVisualWidth(truncatedSubj);
                int previewX = curSubjX + subjVisualWidth + 3;
                int previewWidth = remainingSubjWidth - subjVisualWidth - 3;
                if (previewWidth >= 6)
                {
                    string previewBase = isSelected
                        ? ColorUtils.Blend(theme.SelectionForeground, rowBg, 0.6)
                        : ColorUtils.Blend(theme.MutedForeground, rowBg, 0.35);
                    DrawFadingPreview(buffer, previewX, screenY, GetPreviewText(item.BodyText, previewWidth), previewWidth, previewBase, rowBg);
                }
            }

            // From Column
            string fromLabel = item.IsFromSentFolder ? $"→ {item.ToFull}" : item.FromDisplay;
            string truncatedFrom = ColorUtils.Truncate(fromLabel, fromColWidth);
            buffer.WriteText(fromColX, screenY, truncatedFrom, primaryFg, rowBg, rowBold, fromColWidth);

            // Date Column
            string formattedDate = item.Date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            buffer.WriteText(dateColX, screenY, formattedDate, dateFg, rowBg, bold: isSelected, dateColWidth);
        }
    }
}
