using System;
using System.Collections.Generic;

using NightPost.Models;

namespace NightPost.UI.Views;

/// <summary>
/// Renders a centered modal selection overlay for switching accounts or color themes.
/// </summary>
public sealed class OverlayPickerView
{
    private string _title = string.Empty;
    private string _hint = "Use ↑/↓ to select, Enter to confirm, Esc to cancel";
    private IReadOnlyList<(string Key, string Label, string Subtitle)> _options = Array.Empty<(string, string, string)>();
    private int _selectedIndex;

    /// <summary>
    /// Gets the currently highlighted option key, or null if no options are present.
    /// </summary>
    public string? SelectedKey => _options.Count > 0 && _selectedIndex >= 0 && _selectedIndex < _options.Count
        ? _options[_selectedIndex].Key
        : null;

    /// <summary>
    /// Configures the overlay picker with a title and list of selectable options.
    /// </summary>
    /// <param name="title">The modal window title.</param>
    /// <param name="options">The list of (Key, Label, Subtitle) tuples.</param>
    /// <param name="activeKey">The key that should be initially highlighted.</param>
    /// <param name="hint">Optional custom instructions string displayed below the title.</param>
    public void Open(
        string title,
        IReadOnlyList<(string Key, string Label, string Subtitle)> options,
        string? activeKey = null,
        string? hint = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(options);

        _title = title;
        _hint = hint ?? "Use ↑/↓ to select, Enter to confirm, Esc to cancel";
        _options = options;
        _selectedIndex = 0;

        if (!string.IsNullOrEmpty(activeKey))
        {
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i].Key, activeKey, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedIndex = i;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Moves the selection highlight up or down within the modal list.
    /// </summary>
    /// <param name="delta">The signed row offset.</param>
    public void MoveSelection(int delta)
    {
        if (_options.Count == 0)
        {
            _selectedIndex = 0;
            return;
        }

        _selectedIndex = (_selectedIndex + delta + _options.Count) % _options.Count;
    }

    /// <summary>
    /// Renders the modal picker box centered over the current screen buffer.
    /// </summary>
    /// <param name="buffer">The target screen buffer.</param>
    /// <param name="theme">The active color theme.</param>
    public void Render(AnsiScreenBuffer buffer, ColorTheme theme)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(theme);

        int boxWidth = Math.Clamp(buffer.Width - 12, 44, 76);
        int boxHeight = Math.Clamp(_options.Count + 6, 8, buffer.Height - 4);
        int boxX = Math.Max(2, (buffer.Width - boxWidth) / 2);
        int boxY = Math.Max(1, (buffer.Height - boxHeight) / 2);

        buffer.FillRect(boxX, boxY, boxWidth, boxHeight, ' ', theme.ReadForeground, theme.HeaderBackground);
        buffer.DrawBox(boxX, boxY, boxWidth, boxHeight, theme.AccentColor, theme.HeaderBackground, _title, theme.HeaderForeground);

        buffer.WriteText(boxX + 2, boxY + 2, ColorUtils.Truncate(_hint, boxWidth - 4), theme.MutedForeground, theme.HeaderBackground);
        buffer.FillRect(boxX + 1, boxY + 3, boxWidth - 2, 1, '─', theme.BorderColor, theme.HeaderBackground);

        int maxRows = Math.Max(1, boxHeight - 5);
        for (int i = 0; i < Math.Min(_options.Count, maxRows); i++)
        {
            int rowY = boxY + 4 + i;
            bool isSelected = i == _selectedIndex;
            string bg = isSelected ? theme.SelectionBackground : theme.HeaderBackground;
            string fg = isSelected ? theme.SelectionForeground : theme.UnreadForeground;
            string subFg = isSelected ? theme.SelectionForeground : theme.MutedForeground;

            buffer.FillRect(boxX + 1, rowY, boxWidth - 2, 1, ' ', fg, bg, bold: isSelected);

            string pointer = isSelected ? " ▸ " : "   ";
            string mainText = pointer + _options[i].Label;
            buffer.WriteText(boxX + 1, rowY, ColorUtils.Truncate(mainText, boxWidth - 4), fg, bg, bold: true);

            int mainWidth = ColorUtils.GetVisualWidth(mainText);
            if (!string.IsNullOrEmpty(_options[i].Subtitle) && boxWidth > mainWidth + 12)
            {
                int subStart = boxX + 2 + mainWidth + 2;
                int subWidth = boxX + boxWidth - 2 - subStart;
                buffer.WriteText(subStart, rowY, ColorUtils.Truncate(_options[i].Subtitle, subWidth), subFg, bg);
            }
        }
    }
}
