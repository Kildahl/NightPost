using System;
using System.Collections.Generic;
using System.Globalization;

using NightPost.Models;

namespace NightPost.UI.Views;

/// <summary>
/// Renders and manages the interactive email composition and reply form view.
/// </summary>
public sealed class ComposeMailView
{
    private const int FIELD_TO = 0;
    private const int FIELD_CC = 1;
    private const int FIELD_SUBJECT = 2;
    private const int FIELD_BODY = 3;
    private const int FIELD_SEND_BUTTON = 4;
    private const int FIELD_CANCEL_BUTTON = 5;

    private int _focusedField;
    private string _toValue = string.Empty;
    private int _toCursor;
    private string _ccValue = string.Empty;
    private int _ccCursor;
    private string _subjectValue = string.Empty;
    private int _subjectCursor;
    private readonly List<string> _bodyLines = new List<string> { string.Empty };
    private int _bodyCursorRow;
    private int _bodyCursorCol;
    private int _bodyScrollOffset;
    private MailItem? _replyTarget;

    /// <summary>
    /// Gets a value indicating whether focus is currently inside a text input field (To, Cc, Subject, or Body).
    /// When true, letter keys like 'q' or 'n' insert text instead of triggering global shortcuts.
    /// </summary>
    public bool IsTypingText => _focusedField >= FIELD_TO && _focusedField <= FIELD_BODY;

    /// <summary>
    /// Gets the recipient 'To' address string entered by the user.
    /// </summary>
    public string ToAddress => _toValue.Trim();

    /// <summary>
    /// Gets the recipient 'Cc' address string entered by the user.
    /// </summary>
    public string CcAddress => _ccValue.Trim();

    /// <summary>
    /// Gets the email subject entered by the user.
    /// </summary>
    public string Subject => _subjectValue.Trim();

    /// <summary>
    /// Gets the complete multi-line email body text.
    /// </summary>
    public string BodyText => string.Join("\n", _bodyLines);

    /// <summary>
    /// Gets the original <see cref="MailItem"/> being replied to, or null when composing a brand new email.
    /// </summary>
    public MailItem? ReplyTarget => _replyTarget;

    /// <summary>
    /// Initializes the view for composing a brand new email.
    /// </summary>
    public void StartNewMail()
    {
        _replyTarget = null;
        _toValue = string.Empty;
        _toCursor = 0;
        _ccValue = string.Empty;
        _ccCursor = 0;
        _subjectValue = string.Empty;
        _subjectCursor = 0;
        _bodyLines.Clear();
        _bodyLines.Add(string.Empty);
        _bodyCursorRow = 0;
        _bodyCursorCol = 0;
        _bodyScrollOffset = 0;
        _focusedField = FIELD_TO;
    }

    /// <summary>
    /// Initializes the view for replying to an existing <see cref="MailItem"/>, pre-populating To, Subject, and quoted body.
    /// </summary>
    /// <param name="original">The message being replied to.</param>
    public void StartReply(MailItem original)
    {
        ArgumentNullException.ThrowIfNull(original);

        _replyTarget = original;
        _toValue = original.ReplyToAddress;
        _toCursor = _toValue.Length;
        _ccValue = string.Empty;
        _ccCursor = 0;

        string baseSubj = original.Subject.Trim();
        _subjectValue = baseSubj.StartsWith("Re:", StringComparison.OrdinalIgnoreCase)
            ? baseSubj
            : $"Re: {baseSubj}";
        _subjectCursor = _subjectValue.Length;

        _bodyLines.Clear();
        _bodyLines.Add(string.Empty);
        _bodyLines.Add(string.Empty);

        string timestamp = original.Date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        _bodyLines.Add($"On {timestamp}, {original.FromFull} wrote:");

        string normalizedOriginal = original.BodyText.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] origLines = normalizedOriginal.Split('\n');
        foreach (string line in origLines)
        {
            _bodyLines.Add($"> { ColorUtils.SanitizeSingleLine(line) }");
        }

        _bodyCursorRow = 0;
        _bodyCursorCol = 0;
        _bodyScrollOffset = 0;
        _focusedField = FIELD_BODY;
    }

    /// <summary>
    /// Processes a keyboard input event within the compose form and indicates whether Send or Cancel was triggered.
    /// </summary>
    /// <param name="keyInfo">The console key event.</param>
    /// <param name="requestSend">Outputs true if the user triggered Send (Ctrl+S or Enter on Send button).</param>
    /// <param name="requestCancel">Outputs true if the user triggered Cancel (Esc or Enter on Cancel button).</param>
    /// <param name="requestQuitApp">Outputs true if 'q' was pressed while focused on a non-text button.</param>
    public void HandleKey(
        ConsoleKeyInfo keyInfo,
        out bool requestSend,
        out bool requestCancel,
        out bool requestQuitApp)
    {
        requestSend = false;
        requestCancel = false;
        requestQuitApp = false;

        if (keyInfo.Key == ConsoleKey.Escape)
        {
            requestCancel = true;
            return;
        }

        if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Control) && keyInfo.Key == ConsoleKey.S)
        {
            requestSend = true;
            return;
        }

        if (keyInfo.Key == ConsoleKey.Tab)
        {
            if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
            {
                _focusedField = (_focusedField - 1 + 6) % 6;
            }
            else
            {
                _focusedField = (_focusedField + 1) % 6;
            }

            return;
        }

        if (_focusedField == FIELD_SEND_BUTTON || _focusedField == FIELD_CANCEL_BUTTON)
        {
            if (keyInfo.KeyChar == 'q' || keyInfo.KeyChar == 'Q')
            {
                requestQuitApp = true;
                return;
            }

            if (keyInfo.Key == ConsoleKey.LeftArrow || keyInfo.Key == ConsoleKey.RightArrow)
            {
                _focusedField = _focusedField == FIELD_SEND_BUTTON ? FIELD_CANCEL_BUTTON : FIELD_SEND_BUTTON;
                return;
            }

            if (keyInfo.Key == ConsoleKey.UpArrow)
            {
                _focusedField = FIELD_BODY;
                return;
            }

            if (keyInfo.Key == ConsoleKey.Enter || keyInfo.Key == ConsoleKey.Spacebar)
            {
                if (_focusedField == FIELD_SEND_BUTTON)
                {
                    requestSend = true;
                }
                else
                {
                    requestCancel = true;
                }

                return;
            }

            return;
        }

        if (_focusedField == FIELD_TO)
        {
            HandleSingleLineInput(keyInfo, ref _toValue, ref _toCursor, nextFieldOnEnter: FIELD_CC, prevFieldOnUp: -1, nextFieldOnDown: FIELD_CC);
        }
        else if (_focusedField == FIELD_CC)
        {
            HandleSingleLineInput(keyInfo, ref _ccValue, ref _ccCursor, nextFieldOnEnter: FIELD_SUBJECT, prevFieldOnUp: FIELD_TO, nextFieldOnDown: FIELD_SUBJECT);
        }
        else if (_focusedField == FIELD_SUBJECT)
        {
            HandleSingleLineInput(keyInfo, ref _subjectValue, ref _subjectCursor, nextFieldOnEnter: FIELD_BODY, prevFieldOnUp: FIELD_CC, nextFieldOnDown: FIELD_BODY);
        }
        else if (_focusedField == FIELD_BODY)
        {
            HandleBodyInput(keyInfo);
        }
    }

    /// <summary>
    /// Renders the compose form into the screen buffer and positions the hardware cursor.
    /// </summary>
    /// <param name="buffer">The target screen buffer.</param>
    /// <param name="theme">The active color theme.</param>
    /// <param name="account">The sending mail account.</param>
    public void Render(AnsiScreenBuffer buffer, ColorTheme theme, MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(account);

        int width = buffer.Width;
        int height = buffer.Height;

        // Top bar (row 0)
        buffer.FillRect(0, 0, width, 1, ' ', theme.HeaderForeground, theme.HeaderBackground, bold: true);
        string modeTitle = _replyTarget is not null
            ? $" ◈ NIGHTPOST // REPLY TO #{_replyTarget.SequentialId} — {account.EmailAddress}"
            : $" ◈ NIGHTPOST // COMPOSE NEW MAIL — {account.EmailAddress}";
        buffer.WriteText(0, 0, modeTitle, theme.HeaderForeground, theme.HeaderBackground, bold: true, width);

        // Header envelope box (rows 1..6)
        buffer.FillRect(0, 1, width, 6, ' ', theme.ReadForeground, theme.HeaderBackground);
        buffer.DrawBox(0, 1, width, 6, theme.BorderColor, theme.HeaderBackground, "Message Envelope", theme.AccentColor);

        int inputStartCol = 13;
        int inputWidth = Math.Max(10, width - inputStartCol - 3);

        // Row 2: From (read-only)
        buffer.WriteText(2, 2, "From    :", theme.MutedForeground, theme.HeaderBackground, bold: true);
        buffer.WriteText(inputStartCol, 2, ColorUtils.Truncate(account.GetFormattedSender(), inputWidth), theme.UnreadForeground, theme.HeaderBackground, bold: true);

        // Row 3: To
        RenderSingleLineField(buffer, theme, row: 3, "To      :", _toValue, _toCursor, isFocused: _focusedField == FIELD_TO, inputStartCol, inputWidth);

        // Row 4: Cc
        RenderSingleLineField(buffer, theme, row: 4, "Cc      :", _ccValue, _ccCursor, isFocused: _focusedField == FIELD_CC, inputStartCol, inputWidth);

        // Row 5: Subject
        RenderSingleLineField(buffer, theme, row: 5, "Subject :", _subjectValue, _subjectCursor, isFocused: _focusedField == FIELD_SUBJECT, inputStartCol, inputWidth);

        // Body Editor Box (rows 7 .. height - 4)
        int bodyBoxY = 7;
        int bodyBoxHeight = Math.Max(4, height - bodyBoxY - 3);
        string bodyBorderColor = _focusedField == FIELD_BODY ? theme.AccentColor : theme.BorderColor;

        buffer.FillRect(0, bodyBoxY, width, bodyBoxHeight, ' ', theme.InputForeground, theme.InputBackground);
        buffer.DrawBox(0, bodyBoxY, width, bodyBoxHeight, bodyBorderColor, theme.InputBackground, "Mail Body", theme.HeaderForeground);

        int bodyViewportHeight = Math.Max(1, bodyBoxHeight - 2);
        int bodyViewportWidth = Math.Max(10, width - 4);

        if (_bodyCursorRow < _bodyScrollOffset)
        {
            _bodyScrollOffset = _bodyCursorRow;
        }
        else if (_bodyCursorRow >= _bodyScrollOffset + bodyViewportHeight)
        {
            _bodyScrollOffset = _bodyCursorRow - bodyViewportHeight + 1;
        }

        _bodyScrollOffset = Math.Clamp(_bodyScrollOffset, 0, Math.Max(0, _bodyLines.Count - bodyViewportHeight));

        for (int i = 0; i < bodyViewportHeight; i++)
        {
            int lineIndex = _bodyScrollOffset + i;
            if (lineIndex >= _bodyLines.Count)
            {
                break;
            }

            string line = _bodyLines[lineIndex];
            int horizOffset = 0;
            if (_focusedField == FIELD_BODY && lineIndex == _bodyCursorRow && _bodyCursorCol >= bodyViewportWidth)
            {
                horizOffset = _bodyCursorCol - bodyViewportWidth + 1;
            }

            string visibleSlice = horizOffset < line.Length
                ? line.Substring(horizOffset, Math.Min(bodyViewportWidth, line.Length - horizOffset))
                : string.Empty;

            bool isQuoted = line.TrimStart().StartsWith('>');
            string lineFg = isQuoted ? theme.MutedForeground : theme.InputForeground;

            buffer.WriteText(2, bodyBoxY + 1 + i, visibleSlice, lineFg, theme.InputBackground, bold: false, bodyViewportWidth);
        }

        if (_focusedField == FIELD_BODY)
        {
            int curScreenY = bodyBoxY + 1 + (_bodyCursorRow - _bodyScrollOffset);
            int curScreenX = 2 + Math.Min(_bodyCursorCol, bodyViewportWidth - 1);
            buffer.CursorVisible = true;
            buffer.CursorX = curScreenX;
            buffer.CursorY = curScreenY;
        }

        // Action buttons row (height - 2)
        int buttonRow = height - 2;
        buffer.FillRect(0, buttonRow, width, 1, ' ', theme.ReadForeground, theme.Background);

        string sendLabel = "  [ Send Mail (Ctrl+S) ]  ";
        string cancelLabel = "  [ Cancel (Esc) ]  ";

        string sendBg = _focusedField == FIELD_SEND_BUTTON ? theme.SelectionBackground : theme.HeaderBackground;
        string sendFg = _focusedField == FIELD_SEND_BUTTON ? theme.SelectionForeground : theme.AccentColor;

        string cancelBg = _focusedField == FIELD_CANCEL_BUTTON ? theme.SelectionBackground : theme.HeaderBackground;
        string cancelFg = _focusedField == FIELD_CANCEL_BUTTON ? theme.SelectionForeground : theme.ReadForeground;

        buffer.WriteText(2, buttonRow, sendLabel, sendFg, sendBg, bold: true);
        buffer.WriteText(2 + sendLabel.Length + 3, buttonRow, cancelLabel, cancelFg, cancelBg, bold: true);
    }

    /// <summary>
    /// Renders a single-line editable header field and updates the hardware cursor if focused.
    /// </summary>
    private static void RenderSingleLineField(
        AnsiScreenBuffer buffer,
        ColorTheme theme,
        int row,
        string label,
        string value,
        int cursorIndex,
        bool isFocused,
        int startCol,
        int maxWidth)
    {
        string labelColor = isFocused ? theme.AccentColor : theme.ReadForeground;
        string fieldBg = isFocused ? theme.InputBackground : theme.HeaderBackground;
        string fieldFg = isFocused ? theme.InputForeground : theme.StatusBarForeground;

        buffer.WriteText(2, row, label, labelColor, theme.HeaderBackground, bold: isFocused);
        buffer.FillRect(startCol, row, maxWidth, 1, ' ', fieldFg, fieldBg);

        int scrollX = 0;
        if (cursorIndex >= maxWidth)
        {
            scrollX = cursorIndex - maxWidth + 1;
        }

        string visible = scrollX < value.Length
            ? value.Substring(scrollX, Math.Min(maxWidth, value.Length - scrollX))
            : string.Empty;

        buffer.WriteText(startCol, row, visible, fieldFg, fieldBg, bold: isFocused, maxWidth);

        if (isFocused)
        {
            buffer.CursorVisible = true;
            buffer.CursorX = startCol + (cursorIndex - scrollX);
            buffer.CursorY = row;
        }
    }

    /// <summary>
    /// Handles keystrokes inside a single-line header field.
    /// </summary>
    private void HandleSingleLineInput(
        ConsoleKeyInfo keyInfo,
        ref string text,
        ref int cursor,
        int nextFieldOnEnter,
        int prevFieldOnUp,
        int nextFieldOnDown)
    {
        cursor = Math.Clamp(cursor, 0, text.Length);

        switch (keyInfo.Key)
        {
            case ConsoleKey.Enter:
                _focusedField = nextFieldOnEnter;
                return;

            case ConsoleKey.UpArrow:
                if (prevFieldOnUp >= 0)
                {
                    _focusedField = prevFieldOnUp;
                }

                return;

            case ConsoleKey.DownArrow:
                if (nextFieldOnDown >= 0)
                {
                    _focusedField = nextFieldOnDown;
                }

                return;

            case ConsoleKey.LeftArrow:
                if (cursor > 0)
                {
                    cursor--;
                }

                return;

            case ConsoleKey.RightArrow:
                if (cursor < text.Length)
                {
                    cursor++;
                }

                return;

            case ConsoleKey.Home:
                cursor = 0;
                return;

            case ConsoleKey.End:
                cursor = text.Length;
                return;

            case ConsoleKey.Backspace:
                if (cursor > 0)
                {
                    text = text.Remove(cursor - 1, 1);
                    cursor--;
                }

                return;

            case ConsoleKey.Delete:
                if (cursor < text.Length)
                {
                    text = text.Remove(cursor, 1);
                }

                return;

            default:
                if (!char.IsControl(keyInfo.KeyChar))
                {
                    text = text.Insert(cursor, keyInfo.KeyChar.ToString());
                    cursor++;
                }

                return;
        }
    }

    /// <summary>
    /// Handles keystrokes inside the multi-line message body editor.
    /// </summary>
    private void HandleBodyInput(ConsoleKeyInfo keyInfo)
    {
        _bodyCursorRow = Math.Clamp(_bodyCursorRow, 0, _bodyLines.Count - 1);
        string currentLine = _bodyLines[_bodyCursorRow];
        _bodyCursorCol = Math.Clamp(_bodyCursorCol, 0, currentLine.Length);

        switch (keyInfo.Key)
        {
            case ConsoleKey.Enter:
            {
                string leftPart = currentLine.Substring(0, _bodyCursorCol);
                string rightPart = currentLine.Substring(_bodyCursorCol);
                _bodyLines[_bodyCursorRow] = leftPart;
                _bodyLines.Insert(_bodyCursorRow + 1, rightPart);
                _bodyCursorRow++;
                _bodyCursorCol = 0;
                return;
            }

            case ConsoleKey.UpArrow:
            {
                if (_bodyCursorRow > 0)
                {
                    _bodyCursorRow--;
                    _bodyCursorCol = Math.Min(_bodyCursorCol, _bodyLines[_bodyCursorRow].Length);
                }
                else
                {
                    _focusedField = FIELD_SUBJECT;
                }

                return;
            }

            case ConsoleKey.DownArrow:
            {
                if (_bodyCursorRow < _bodyLines.Count - 1)
                {
                    _bodyCursorRow++;
                    _bodyCursorCol = Math.Min(_bodyCursorCol, _bodyLines[_bodyCursorRow].Length);
                }

                return;
            }

            case ConsoleKey.PageUp:
            {
                _bodyCursorRow = Math.Max(0, _bodyCursorRow - 10);
                _bodyCursorCol = Math.Min(_bodyCursorCol, _bodyLines[_bodyCursorRow].Length);
                return;
            }

            case ConsoleKey.PageDown:
            {
                _bodyCursorRow = Math.Min(_bodyLines.Count - 1, _bodyCursorRow + 10);
                _bodyCursorCol = Math.Min(_bodyCursorCol, _bodyLines[_bodyCursorRow].Length);
                return;
            }

            case ConsoleKey.LeftArrow:
            {
                if (_bodyCursorCol > 0)
                {
                    _bodyCursorCol--;
                }
                else if (_bodyCursorRow > 0)
                {
                    _bodyCursorRow--;
                    _bodyCursorCol = _bodyLines[_bodyCursorRow].Length;
                }

                return;
            }

            case ConsoleKey.RightArrow:
            {
                if (_bodyCursorCol < currentLine.Length)
                {
                    _bodyCursorCol++;
                }
                else if (_bodyCursorRow < _bodyLines.Count - 1)
                {
                    _bodyCursorRow++;
                    _bodyCursorCol = 0;
                }

                return;
            }

            case ConsoleKey.Home:
            {
                _bodyCursorCol = 0;
                return;
            }

            case ConsoleKey.End:
            {
                _bodyCursorCol = currentLine.Length;
                return;
            }

            case ConsoleKey.Backspace:
            {
                if (_bodyCursorCol > 0)
                {
                    _bodyLines[_bodyCursorRow] = currentLine.Remove(_bodyCursorCol - 1, 1);
                    _bodyCursorCol--;
                }
                else if (_bodyCursorRow > 0)
                {
                    string prevLine = _bodyLines[_bodyCursorRow - 1];
                    int newCol = prevLine.Length;
                    _bodyLines[_bodyCursorRow - 1] = prevLine + currentLine;
                    _bodyLines.RemoveAt(_bodyCursorRow);
                    _bodyCursorRow--;
                    _bodyCursorCol = newCol;
                }

                return;
            }

            case ConsoleKey.Delete:
            {
                if (_bodyCursorCol < currentLine.Length)
                {
                    _bodyLines[_bodyCursorRow] = currentLine.Remove(_bodyCursorCol, 1);
                }
                else if (_bodyCursorRow < _bodyLines.Count - 1)
                {
                    _bodyLines[_bodyCursorRow] = currentLine + _bodyLines[_bodyCursorRow + 1];
                    _bodyLines.RemoveAt(_bodyCursorRow + 1);
                }

                return;
            }

            default:
            {
                if (!char.IsControl(keyInfo.KeyChar))
                {
                    _bodyLines[_bodyCursorRow] = currentLine.Insert(_bodyCursorCol, keyInfo.KeyChar.ToString());
                    _bodyCursorCol++;
                }

                return;
            }
        }
    }
}
