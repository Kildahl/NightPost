using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using NightPost.Configuration;
using NightPost.Models;
using NightPost.Services;
using NightPost.UI.Views;

namespace NightPost.UI;

/// <summary>
/// Coordinates the full-screen terminal user interface lifecycle, view transitions, live Maildir watching, and keyboard routing.
/// </summary>
public sealed class TuiApplication : IDisposable
{
    private const int MODE_INBOX = 0;
    private const int MODE_OPEN_MAIL = 1;
    private const int MODE_COMPOSE = 2;
    private const int MODE_ACCOUNT_PICKER = 3;
    private const int MODE_THEME_PICKER = 4;
    private const int MODE_FOLDER_PICKER = 5;
    private const int MODE_MOVE_PICKER = 6;
    private const int MODE_CREATE_FOLDER = 7;
    private const int MODE_ATTACHMENT_PICKER = 8;

    private readonly AppConfig _config;
    private readonly IAccountResolver _accountResolver;
    private readonly IThemeManager _themeManager;
    private readonly IMaildirService _maildirService;
    private readonly IThreadBuilder _threadBuilder;
    private readonly ISendmailService _sendmailService;

    private readonly InboxView _inboxView = new InboxView();
    private readonly OpenMailView _openMailView = new OpenMailView();
    private readonly ComposeMailView _composeMailView = new ComposeMailView();
    private readonly OverlayPickerView _overlayPickerView = new OverlayPickerView();
    private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();

    private IReadOnlyList<MailAccount> _accounts = Array.Empty<MailAccount>();
    private MailAccount _activeAccount;
    private IReadOnlyList<MailItem> _displayItems = Array.Empty<MailItem>();

    private string _activeFolderKey = MailFolderInfo.INBOX_KEY;
    private string _activeFolderName = "Inbox";
    private int _currentMode = MODE_INBOX;
    private int _modeBeforeCompose = MODE_INBOX;
    private int _modeBeforeMove = MODE_INBOX;
    private IReadOnlyList<MailItem> _mailsToMove = Array.Empty<MailItem>();
    private string _newFolderInput = string.Empty;
    private bool _isStartupAccountPicker;
    private bool _isRunning;
    private volatile bool _reloadPending;
    private string? _transientStatusMessage;
    private DateTimeOffset _transientStatusExpiry = DateTimeOffset.MinValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="TuiApplication"/> class.
    /// </summary>
    /// <param name="config">The application configuration.</param>
    /// <param name="accountResolver">The account discovery and resolution service.</param>
    /// <param name="themeManager">The color theme manager.</param>
    /// <param name="maildirService">The filesystem Maildir service.</param>
    /// <param name="threadBuilder">The conversation thread builder.</param>
    /// <param name="sendmailService">The local sendmail delivery service.</param>
    public TuiApplication(
        AppConfig config,
        IAccountResolver accountResolver,
        IThemeManager themeManager,
        IMaildirService maildirService,
        IThreadBuilder threadBuilder,
        ISendmailService sendmailService)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(accountResolver);
        ArgumentNullException.ThrowIfNull(themeManager);
        ArgumentNullException.ThrowIfNull(maildirService);
        ArgumentNullException.ThrowIfNull(threadBuilder);
        ArgumentNullException.ThrowIfNull(sendmailService);

        _config = config;
        _accountResolver = accountResolver;
        _themeManager = themeManager;
        _maildirService = maildirService;
        _threadBuilder = threadBuilder;
        _sendmailService = sendmailService;
        _activeAccount = new MailAccount("root", "root", "/var/mail");
    }

    /// <summary>
    /// Runs the interactive TUI loop until the user exits.
    /// </summary>
    /// <param name="cliAccountArg">Optional CLI argument specifying the account to open.</param>
    /// <returns>Process exit code (0 for normal exit).</returns>
    public int Run(string? cliAccountArg)
    {
        _accounts = _accountResolver.DiscoverAccounts();
        if (_accounts.Count == 0)
        {
            Console.Error.WriteLine("No Maildir mailboxes found under /var/mail/vhosts or ~/Maildir.");
            return 1;
        }

        MailAccount? resolved = _accountResolver.ResolveStartupAccount(cliAccountArg, _accounts);
        if (resolved is not null)
        {
            SwitchToAccount(resolved);
            _currentMode = MODE_INBOX;
        }
        else
        {
            SwitchToAccount(_accounts[0]);
            OpenAccountPicker(isStartupFallback: true);
        }

        EnterAlternateScreen();
        try
        {
            int initialW = SafeWindowWidth();
            int initialH = SafeWindowHeight();
            var screenBuffer = new AnsiScreenBuffer(initialW, initialH);

            _isRunning = true;
            while (_isRunning)
            {
                if (_reloadPending)
                {
                    _reloadPending = false;
                    ReloadActiveMailbox();
                }

                int curW = SafeWindowWidth();
                int curH = SafeWindowHeight();
                screenBuffer.EnsureSize(curW, curH);

                RenderFrame(screenBuffer);
                screenBuffer.RenderToConsole();

                // Poll for key press or filesystem notification every 50ms
                while (_isRunning && !Console.KeyAvailable && !_reloadPending)
                {
                    if (SafeWindowWidth() != curW || SafeWindowHeight() != curH)
                    {
                        break;
                    }

                    Thread.Sleep(40);
                }

                if (_isRunning && Console.KeyAvailable)
                {
                    ConsoleKeyInfo keyInfo = Console.ReadKey(intercept: true);
                    ProcessKeyPress(keyInfo);
                }
            }
        }
        finally
        {
            DisposeWatchers();
            ExitAlternateScreen();
        }

        return 0;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeWatchers();
    }

    /// <summary>
    /// Renders the active view and the bottom status bar into the screen buffer.
    /// </summary>
    /// <param name="buffer">The screen buffer to populate.</param>
    private void RenderFrame(AnsiScreenBuffer buffer)
    {
        ColorTheme theme = _themeManager.CurrentTheme;
        buffer.Clear(theme.ReadForeground, theme.Background);

        switch (_currentMode)
        {
            case MODE_INBOX:
                _inboxView.Render(buffer, theme, _activeAccount, _displayItems, _activeFolderName);
                break;

            case MODE_OPEN_MAIL:
                _openMailView.Render(buffer, theme, _activeAccount);
                break;

            case MODE_COMPOSE:
                _composeMailView.Render(buffer, theme, _activeAccount);
                break;

            case MODE_ACCOUNT_PICKER:
            case MODE_THEME_PICKER:
            case MODE_FOLDER_PICKER:
            case MODE_MOVE_PICKER:
            case MODE_ATTACHMENT_PICKER:
                if (_currentMode == MODE_ATTACHMENT_PICKER || (_modeBeforeMove == MODE_OPEN_MAIL && _currentMode == MODE_MOVE_PICKER))
                {
                    _openMailView.Render(buffer, theme, _activeAccount);
                }
                else
                {
                    _inboxView.Render(buffer, theme, _activeAccount, _displayItems, _activeFolderName);
                }
                _overlayPickerView.Render(buffer, theme);
                break;

            case MODE_CREATE_FOLDER:
                _inboxView.Render(buffer, theme, _activeAccount, _displayItems, _activeFolderName);
                break;
        }

        RenderBottomStatusBar(buffer, theme);
    }

    /// <summary>
    /// Renders the always-visible bottom status line containing active keybindings and the email account name.
    /// </summary>
    /// <param name="buffer">The target screen buffer.</param>
    /// <param name="theme">The active color theme.</param>
    private void RenderBottomStatusBar(AnsiScreenBuffer buffer, ColorTheme theme)
    {
        int row = buffer.Height - 1;
        int width = buffer.Width;

        buffer.FillRect(0, row, width, 1, ' ', theme.StatusBarForeground, theme.StatusBarBackground);

        string accountBadge = $" [{_activeAccount.EmailAddress}] ";
        int maxLeftWidth = Math.Max(10, width - accountBadge.Length - 2);

        if (_currentMode == MODE_INBOX && _inboxView.IsEnteringId)
        {
            string prompt = $" Go to ID: {_inboxView.IdInputBuffer}█   (Enter: Highlight ID | Esc: Cancel)";
            buffer.WriteText(0, row, ColorUtils.Truncate(prompt, maxLeftWidth), theme.UnreadForeground, theme.StatusBarBackground, bold: true, maxLeftWidth);
            buffer.WriteText(width - accountBadge.Length, row, accountBadge, theme.AccentColor, theme.StatusBarBackground, bold: true);
            return;
        }

        if (_currentMode == MODE_OPEN_MAIL && _openMailView.IsPromptingAttachmentSave)
        {
            string prompt = $" Save attachments to dir: {_openMailView.SaveDirectoryInput}█   (Enter: Save | Esc: Cancel)";
            buffer.WriteText(0, row, ColorUtils.Truncate(prompt, maxLeftWidth), theme.UnreadForeground, theme.StatusBarBackground, bold: true, maxLeftWidth);
            buffer.WriteText(width - accountBadge.Length, row, accountBadge, theme.AccentColor, theme.StatusBarBackground, bold: true);
            return;
        }

        if (_currentMode == MODE_CREATE_FOLDER)
        {
            string prompt = $" New folder name: {_newFolderInput}█   (Enter: Create | Esc: Cancel)";
            buffer.WriteText(0, row, ColorUtils.Truncate(prompt, maxLeftWidth), theme.UnreadForeground, theme.StatusBarBackground, bold: true, maxLeftWidth);
            buffer.WriteText(width - accountBadge.Length, row, accountBadge, theme.AccentColor, theme.StatusBarBackground, bold: true);
            return;
        }

        string optionsText = GetStatusOptionsForCurrentMode();

        if (!string.IsNullOrEmpty(_transientStatusMessage) && DateTimeOffset.UtcNow < _transientStatusExpiry)
        {
            string combined = $" ★ {_transientStatusMessage}  │  {optionsText}";
            buffer.WriteText(0, row, ColorUtils.Truncate(combined, maxLeftWidth), theme.UnreadForeground, theme.StatusBarBackground, bold: true, maxLeftWidth);
        }
        else
        {
            _transientStatusMessage = null;
            buffer.WriteText(0, row, ColorUtils.Truncate(" " + optionsText, maxLeftWidth), theme.StatusBarForeground, theme.StatusBarBackground, bold: false, maxLeftWidth);
        }

        buffer.WriteText(width - accountBadge.Length, row, accountBadge, theme.AccentColor, theme.StatusBarBackground, bold: true);
    }

    /// <summary>
    /// Returns the human-readable keybinding guide for the currently active view.
    /// </summary>
    private string GetStatusOptionsForCurrentMode()
    {
        switch (_currentMode)
        {
            case MODE_INBOX:
                return _inboxView.HasMarkedItems
                    ? $"Selected:{_inboxView.MarkedCount}  d/Del:Delete  m:Move  u:Read/Unread  c:Thread  Space/Ins:Toggle  Esc:Clear"
                    : "↑/↓:Select  Shift+↑/↓:Range  Space/Ins:Mark  c:Thread  u:Read/Unread  Enter:Open  m:Move  d/Del:Delete  f:Folders  a:Accounts  t:Theme  q:Quit";

            case MODE_OPEN_MAIL:
            {
                bool hasAttach = _openMailView.CurrentMail is not null && _openMailView.CurrentMail.Attachments.Count > 0;
                string attachOption = hasAttach ? "s:Save Attach  " : string.Empty;
                return $"↑/↓:Scroll  r:Reply  m:Move  d/Del:Delete  n:New  Tab:Next Account  {attachOption}Esc/Backspace:Back  q:Quit";
            }

            case MODE_COMPOSE:
                return "Tab:Next Field  Ctrl+S:Send  Esc:Cancel";

            case MODE_ACCOUNT_PICKER:
                return "↑/↓:Select Account  Enter:Open  Esc:Cancel  q:Quit";

            case MODE_FOLDER_PICKER:
                return "↑/↓:Select Folder  Enter:Open  n:New Folder  Esc:Cancel  q:Quit";

            case MODE_MOVE_PICKER:
                return "↑/↓:Select Destination  Enter:Move  Esc:Cancel  q:Quit";

            case MODE_CREATE_FOLDER:
                return "Type folder name  Enter:Create  Esc:Cancel";

            case MODE_THEME_PICKER:
                return "↑/↓:Preview Theme  Enter:Apply  Esc:Cancel  q:Quit";

            case MODE_ATTACHMENT_PICKER:
                return "↑/↓:Move  Shift+↑/↓:Range  Space/Ins:Toggle  Ctrl+A:All  Enter:Save Selected  Esc:Cancel";

            default:
                return "Esc/q:Quit";
        }
    }

    /// <summary>
    /// Dispatches a keyboard event to the active view handler.
    /// </summary>
    /// <param name="keyInfo">The key event read from the console.</param>
    private void ProcessKeyPress(ConsoleKeyInfo keyInfo)
    {
        switch (_currentMode)
        {
            case MODE_INBOX:
                HandleInboxKey(keyInfo);
                break;

            case MODE_OPEN_MAIL:
                HandleOpenMailKey(keyInfo);
                break;

            case MODE_COMPOSE:
                HandleComposeKey(keyInfo);
                break;

            case MODE_ACCOUNT_PICKER:
                HandleAccountPickerKey(keyInfo);
                break;

            case MODE_THEME_PICKER:
                HandleThemePickerKey(keyInfo);
                break;

            case MODE_FOLDER_PICKER:
                HandleFolderPickerKey(keyInfo);
                break;

            case MODE_MOVE_PICKER:
                HandleMovePickerKey(keyInfo);
                break;

            case MODE_CREATE_FOLDER:
                HandleCreateFolderKey(keyInfo);
                break;

            case MODE_ATTACHMENT_PICKER:
                HandleAttachmentPickerKey(keyInfo);
                break;
        }
    }

    /// <summary>
    /// Handles keyboard input in the main Inbox view.
    /// </summary>
    private void HandleInboxKey(ConsoleKeyInfo keyInfo)
    {
        if (_inboxView.IsEnteringId)
        {
            if (keyInfo.Key == ConsoleKey.Escape)
            {
                _inboxView.ClearIdPrompt();
                return;
            }

            if (keyInfo.Key == ConsoleKey.Backspace)
            {
                _inboxView.BackspaceIdDigit();
                return;
            }

            if (keyInfo.Key == ConsoleKey.Enter)
            {
                _ = _inboxView.TryCommitIdJump(_displayItems, out string? feedback);
                if (!string.IsNullOrEmpty(feedback))
                {
                    SetStatusNotification(feedback);
                }

                return;
            }

            if (char.IsDigit(keyInfo.KeyChar))
            {
                _inboxView.AppendIdDigit(keyInfo.KeyChar);
                return;
            }

            _inboxView.ClearIdPrompt();
        }

        if (char.IsDigit(keyInfo.KeyChar))
        {
            _inboxView.AppendIdDigit(keyInfo.KeyChar);
            return;
        }

        switch (keyInfo.Key)
        {
            case ConsoleKey.Tab:
                CycleAccount(keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift) ? -1 : 1);
                return;

            case ConsoleKey.A:
                if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Control))
                {
                    _inboxView.ToggleSelectAll(_displayItems);
                    if (_inboxView.HasMarkedItems)
                    {
                        SetStatusNotification($"Selected all {_inboxView.MarkedCount} mail(s).");
                    }
                    else
                    {
                        SetStatusNotification("Selection cleared.");
                    }

                    return;
                }

                break;

            case ConsoleKey.Spacebar:
            case ConsoleKey.Insert:
                _inboxView.ToggleMarkCurrent(_displayItems);
                return;

            case ConsoleKey.Escape:
            case ConsoleKey.Backspace:
                if (keyInfo.Key == ConsoleKey.Escape && _inboxView.HasMarkedItems)
                {
                    _inboxView.ClearSelection();
                    SetStatusNotification("Selection cleared.");
                    return;
                }

                if (!string.Equals(_activeFolderKey, MailFolderInfo.INBOX_KEY, StringComparison.Ordinal))
                {
                    OpenFolder(MailFolderInfo.INBOX_KEY, "Inbox");
                }
                else if (keyInfo.Key == ConsoleKey.Escape)
                {
                    _isRunning = false;
                }

                return;

            case ConsoleKey.UpArrow:
                if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
                {
                    _inboxView.ExtendSelection(-1, _displayItems);
                }
                else
                {
                    _inboxView.MoveSelection(-1, _displayItems.Count);
                }

                return;

            case ConsoleKey.DownArrow:
                if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
                {
                    _inboxView.ExtendSelection(1, _displayItems);
                }
                else
                {
                    _inboxView.MoveSelection(1, _displayItems.Count);
                }

                return;

            case ConsoleKey.PageUp:
                if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
                {
                    _inboxView.ExtendSelection(-10, _displayItems);
                }
                else
                {
                    _inboxView.MoveSelection(-10, _displayItems.Count);
                }

                return;

            case ConsoleKey.PageDown:
                if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
                {
                    _inboxView.ExtendSelection(10, _displayItems);
                }
                else
                {
                    _inboxView.MoveSelection(10, _displayItems.Count);
                }

                return;

            case ConsoleKey.Home:
                if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
                {
                    _inboxView.ExtendSelectionTo(0, _displayItems);
                }
                else
                {
                    _inboxView.MoveSelection(-_displayItems.Count, _displayItems.Count);
                }

                return;

            case ConsoleKey.End:
                if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
                {
                    _inboxView.ExtendSelectionTo(Math.Max(0, _displayItems.Count - 1), _displayItems);
                }
                else
                {
                    _inboxView.MoveSelection(_displayItems.Count, _displayItems.Count);
                }

                return;

            case ConsoleKey.Enter:
                OpenSelectedInboxMail();
                return;

            case ConsoleKey.Delete:
                DeleteSelectedInboxMail();
                return;
        }

        char lower = char.ToLowerInvariant(keyInfo.KeyChar);
        switch (lower)
        {
            case 'q':
                _isRunning = false;
                return;

            case 'd':
                DeleteSelectedInboxMail();
                return;

            case 'm':
                if (_displayItems.Count > 0)
                {
                    _mailsToMove = _inboxView.GetActionTargets(_displayItems);
                    _modeBeforeMove = MODE_INBOX;
                    OpenMovePicker();
                }
                return;

            case 'n':
                _modeBeforeCompose = MODE_INBOX;
                _composeMailView.StartNewMail();
                _currentMode = MODE_COMPOSE;
                return;

            case 'a':
                OpenAccountPicker(isStartupFallback: false);
                return;

            case 'f':
                OpenFolderPicker();
                return;

            case 't':
                OpenThemePicker();
                return;

            case 'c':
                if (_displayItems.Count > 0)
                {
                    int threadCount = _inboxView.ToggleThreadSelection(_displayItems, out bool added);
                    SetStatusNotification(added
                        ? $"Selected thread ({threadCount} mail(s))."
                        : $"Cleared thread ({threadCount} mail(s)).");
                }
                return;

            case 'u':
                ToggleReadStateOnSelection();
                return;
        }
    }

    /// <summary>
    /// Handles keyboard input in the Open Mail reader view.
    /// </summary>
    private void HandleOpenMailKey(ConsoleKeyInfo keyInfo)
    {
        if (_openMailView.IsPromptingAttachmentSave)
        {
            _ = _openMailView.HandleAttachmentSaveKey(keyInfo, out string? feedback);
            if (!string.IsNullOrEmpty(feedback))
            {
                SetStatusNotification(feedback);
            }

            return;
        }

        switch (keyInfo.Key)
        {
            case ConsoleKey.Tab:
                CycleAccount(keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift) ? -1 : 1);
                _currentMode = MODE_INBOX;
                return;

            case ConsoleKey.Escape:
            case ConsoleKey.Backspace:
                _currentMode = MODE_INBOX;
                return;

            case ConsoleKey.UpArrow:
                _openMailView.Scroll(-1);
                return;

            case ConsoleKey.DownArrow:
                _openMailView.Scroll(1);
                return;

            case ConsoleKey.PageUp:
                _openMailView.Scroll(-12);
                return;

            case ConsoleKey.PageDown:
                _openMailView.Scroll(12);
                return;

            case ConsoleKey.Home:
                _openMailView.ScrollToTop();
                return;

            case ConsoleKey.End:
                _openMailView.ScrollToBottom(SafeWindowHeight() - 10);
                return;

            case ConsoleKey.Delete:
                DeleteCurrentOpenMail();
                return;
        }

        char lower = char.ToLowerInvariant(keyInfo.KeyChar);
        switch (lower)
        {
            case 'q':
                _isRunning = false;
                return;

            case 'd':
                DeleteCurrentOpenMail();
                return;

            case 'r':
                if (_openMailView.CurrentMail is not null)
                {
                    _modeBeforeCompose = MODE_OPEN_MAIL;
                    _composeMailView.StartReply(_openMailView.CurrentMail);
                    _currentMode = MODE_COMPOSE;
                }

                return;

            case 'm':
                if (_openMailView.CurrentMail is not null)
                {
                    _mailsToMove = new[] { _openMailView.CurrentMail };
                    _modeBeforeMove = MODE_OPEN_MAIL;
                    OpenMovePicker();
                }
                return;

            case 'n':
                _modeBeforeCompose = MODE_OPEN_MAIL;
                _composeMailView.StartNewMail();
                _currentMode = MODE_COMPOSE;
                return;

            case 's':
                if (_openMailView.CurrentMail is not null && _openMailView.CurrentMail.Attachments.Count > 0)
                {
                    if (_openMailView.CurrentMail.Attachments.Count == 1)
                    {
                        _openMailView.BeginAttachmentSavePrompt(GetDefaultAttachmentSaveDir());
                    }
                    else
                    {
                        OpenAttachmentPicker();
                    }
                }

                return;
        }
    }

    /// <summary>
    /// Handles keyboard input in the Compose / Reply view.
    /// </summary>
    private void HandleComposeKey(ConsoleKeyInfo keyInfo)
    {
        _composeMailView.HandleKey(keyInfo, out bool requestSend, out bool requestCancel, out bool requestQuitApp);

        if (requestQuitApp)
        {
            _isRunning = false;
            return;
        }

        if (requestCancel)
        {
            _currentMode = _modeBeforeCompose;
            SetStatusNotification("Message draft discarded.");
            return;
        }

        if (requestSend)
        {
            bool sent = _sendmailService.SendEmail(
                _activeAccount,
                _composeMailView.ToAddress,
                _composeMailView.CcAddress,
                _composeMailView.Subject,
                _composeMailView.BodyText,
                _composeMailView.ReplyTarget,
                out string? error);

            if (sent)
            {
                ReloadActiveMailbox();
                _currentMode = MODE_INBOX;
                SetStatusNotification($"Mail sent to {_composeMailView.ToAddress}.");
            }
            else
            {
                SetStatusNotification($"Send failed: {error}");
            }
        }
    }

    /// <summary>
    /// Handles keyboard input in the Account Picker modal overlay.
    /// </summary>
    private void HandleAccountPickerKey(ConsoleKeyInfo keyInfo)
    {
        if (keyInfo.Key == ConsoleKey.Escape)
        {
            if (_isStartupAccountPicker)
            {
                _isRunning = false;
            }
            else
            {
                _currentMode = MODE_INBOX;
            }

            return;
        }

        if (keyInfo.KeyChar == 'q' || keyInfo.KeyChar == 'Q')
        {
            _isRunning = false;
            return;
        }

        if (keyInfo.Key == ConsoleKey.UpArrow)
        {
            _overlayPickerView.MoveSelection(-1);
            return;
        }

        if (keyInfo.Key == ConsoleKey.DownArrow)
        {
            _overlayPickerView.MoveSelection(1);
            return;
        }

        if (keyInfo.Key == ConsoleKey.Enter)
        {
            string? selectedKey = _overlayPickerView.SelectedKey;
            MailAccount? chosen = _accounts.FirstOrDefault(
                a => string.Equals(a.EmailAddress, selectedKey, StringComparison.OrdinalIgnoreCase));
            if (chosen is not null)
            {
                SwitchToAccount(chosen);
                SetStatusNotification($"Switched account to {chosen.EmailAddress}");
            }

            _isStartupAccountPicker = false;
            _currentMode = MODE_INBOX;
        }
    }

    /// <summary>
    /// Handles keyboard input in the Theme Picker modal overlay.
    /// </summary>
    private void HandleThemePickerKey(ConsoleKeyInfo keyInfo)
    {
        if (keyInfo.Key == ConsoleKey.Escape)
        {
            _currentMode = MODE_INBOX;
            return;
        }

        if (keyInfo.KeyChar == 'q' || keyInfo.KeyChar == 'Q')
        {
            _isRunning = false;
            return;
        }

        if (keyInfo.Key == ConsoleKey.UpArrow)
        {
            _overlayPickerView.MoveSelection(-1);
            if (_overlayPickerView.SelectedKey is not null)
            {
                _ = _themeManager.SetActiveTheme(_overlayPickerView.SelectedKey);
            }

            return;
        }

        if (keyInfo.Key == ConsoleKey.DownArrow)
        {
            _overlayPickerView.MoveSelection(1);
            if (_overlayPickerView.SelectedKey is not null)
            {
                _ = _themeManager.SetActiveTheme(_overlayPickerView.SelectedKey);
            }

            return;
        }

        if (keyInfo.Key == ConsoleKey.Enter)
        {
            if (_overlayPickerView.SelectedKey is not null)
            {
                _ = _themeManager.SetActiveTheme(_overlayPickerView.SelectedKey);
                SetStatusNotification($"Activated theme: {_themeManager.CurrentTheme.Name}");
            }

            _currentMode = MODE_INBOX;
        }
    }

    /// <summary>
    /// Opens the currently highlighted mail item in the Inbox view and marks it as read.
    /// </summary>
    private void OpenSelectedInboxMail()
    {
        if (_displayItems.Count == 0)
        {
            return;
        }

        _inboxView.ClampSelection(_displayItems.Count);
        MailItem selected = _displayItems[_inboxView.SelectedIndex];

        if (selected.IsUnread)
        {
            _maildirService.MarkAsRead(selected, _activeAccount);
        }

        _openMailView.Open(selected);
        _currentMode = MODE_OPEN_MAIL;
    }

    /// <summary>
    /// Moves all marked mail items (or the highlighted item if none are marked) to Trash,
    /// or permanently deletes them when already inside Trash.
    /// </summary>
    private void DeleteSelectedInboxMail()
    {
        if (_displayItems.Count == 0)
        {
            return;
        }

        IReadOnlyList<MailItem> targets = _inboxView.GetActionTargets(_displayItems);
        if (targets.Count == 0)
        {
            return;
        }

        int processed = _maildirService.MoveMultipleToTrash(targets, _activeAccount, out int permanentCount, out string? error);
        _inboxView.ClearSelection();
        ReloadActiveMailbox();
        _inboxView.ClampSelection(_displayItems.Count);

        if (processed == 0)
        {
            SetStatusNotification($"Delete failed: {error}");
            return;
        }

        if (targets.Count == 1)
        {
            string verb = permanentCount > 0 ? $"Permanently deleted mail #{targets[0].SequentialId}" : $"Moved mail #{targets[0].SequentialId} to Trash";
            SetStatusNotification(verb);
        }
        else if (permanentCount == processed)
        {
            SetStatusNotification($"Permanently deleted {processed} mail(s).");
        }
        else if (permanentCount > 0)
        {
            SetStatusNotification($"Processed {processed} mail(s) ({permanentCount} permanently deleted).");
        }
        else
        {
            SetStatusNotification($"Moved {processed} mail(s) to Trash.");
        }
    }

    /// <summary>
    /// Marks all targeted mails read if any are unread, or unread if all are already read.
    /// </summary>
    private void ToggleReadStateOnSelection()
    {
        if (_displayItems.Count == 0)
        {
            return;
        }

        IReadOnlyList<MailItem> targets = _inboxView.GetActionTargets(_displayItems);
        if (targets.Count == 0)
        {
            return;
        }

        bool anyUnread = targets.Any(m => m.IsUnread);
        bool targetUnread = !anyUnread;

        int updated = _maildirService.MarkMultipleReadState(targets, _activeAccount, targetUnread, out string? error);
        ReloadActiveMailbox();

        if (updated == 0)
        {
            SetStatusNotification($"Update failed: {error}");
            return;
        }

        string label = targetUnread ? "unread" : "read";
        if (targets.Count == 1)
        {
            SetStatusNotification($"Marked mail #{targets[0].SequentialId} as {label}.");
        }
        else
        {
            SetStatusNotification($"Marked {updated} mail(s) as {label}.");
        }
    }

    /// <summary>
    /// Returns the default directory path used when prompting to save email attachments.
    /// </summary>
    private string GetDefaultAttachmentSaveDir()
    {
        return !string.IsNullOrWhiteSpace(_config.DefaultAttachmentsSaveDirectory)
            ? _config.DefaultAttachmentsSaveDirectory
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    /// <summary>
    /// Opens a multi-select modal overlay allowing the user to pick which attachments to save.
    /// </summary>
    private void OpenAttachmentPicker()
    {
        MailItem? current = _openMailView.CurrentMail;
        if (current is null || current.Attachments.Count == 0)
        {
            return;
        }

        var options = new List<(string Key, string Label, string Subtitle)>(current.Attachments.Count);
        var initiallyChecked = new List<string>(current.Attachments.Count);

        for (int i = 0; i < current.Attachments.Count; i++)
        {
            MailAttachmentInfo att = current.Attachments[i];
            string key = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            double kb = Math.Max(0.1, att.SizeBytes / 1024.0);
            options.Add((key, att.FileName, $"{kb:0.0} KB"));
            initiallyChecked.Add(key);
        }

        _overlayPickerView.OpenMultiSelect(
            "Select Attachments to Save",
            options,
            initiallyChecked,
            "Space/Ins:Toggle  Shift+↑/↓:Range  Ctrl+A:All  Enter:Save  Esc:Cancel");
        _currentMode = MODE_ATTACHMENT_PICKER;
    }

    /// <summary>
    /// Handles keyboard input in the multi-select attachment picker overlay.
    /// </summary>
    private void HandleAttachmentPickerKey(ConsoleKeyInfo keyInfo)
    {
        if (keyInfo.Key == ConsoleKey.Escape || keyInfo.Key == ConsoleKey.Backspace)
        {
            _currentMode = MODE_OPEN_MAIL;
            return;
        }

        if (keyInfo.Key == ConsoleKey.A && keyInfo.Modifiers.HasFlag(ConsoleModifiers.Control))
        {
            _overlayPickerView.ToggleAllChecked();
            return;
        }

        if (keyInfo.Key == ConsoleKey.Spacebar || keyInfo.Key == ConsoleKey.Insert)
        {
            _overlayPickerView.ToggleCurrentChecked();
            return;
        }

        if (keyInfo.Key == ConsoleKey.UpArrow)
        {
            if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
            {
                _overlayPickerView.ExtendSelection(-1);
            }
            else
            {
                _overlayPickerView.MoveSelection(-1);
            }

            return;
        }

        if (keyInfo.Key == ConsoleKey.DownArrow)
        {
            if (keyInfo.Modifiers.HasFlag(ConsoleModifiers.Shift))
            {
                _overlayPickerView.ExtendSelection(1);
            }
            else
            {
                _overlayPickerView.MoveSelection(1);
            }

            return;
        }

        if (keyInfo.KeyChar == 'q' || keyInfo.KeyChar == 'Q')
        {
            _isRunning = false;
            return;
        }

        if (keyInfo.Key == ConsoleKey.Enter)
        {
            IReadOnlyList<string> checkedKeys = _overlayPickerView.CheckedKeys;
            if (checkedKeys.Count == 0)
            {
                SetStatusNotification("No attachments selected.");
                return;
            }

            var indices = new List<int>(checkedKeys.Count);
            foreach (string key in checkedKeys)
            {
                if (int.TryParse(key, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int idx))
                {
                    indices.Add(idx);
                }
            }

            _currentMode = MODE_OPEN_MAIL;
            _openMailView.BeginAttachmentSavePrompt(GetDefaultAttachmentSaveDir(), indices);
        }
    }

    /// <summary>
    /// Moves the currently open mail to .Trash/cur/ and returns to the Inbox view.
    /// </summary>
    private void DeleteCurrentOpenMail()
    {
        MailItem? current = _openMailView.CurrentMail;
        if (current is null)
        {
            _currentMode = MODE_INBOX;
            return;
        }

        int deletedId = current.SequentialId;
        _maildirService.MoveToTrash(current, _activeAccount);
        ReloadActiveMailbox();
        _inboxView.ClampSelection(_displayItems.Count);
        _currentMode = MODE_INBOX;
        SetStatusNotification($"Moved mail #{deletedId} to .Trash");
    }

    /// <summary>
    /// Switches to the next (or previous) discovered account, wrapping around at the ends.
    /// </summary>
    /// <param name="delta">+1 for next, -1 for previous.</param>
    private void CycleAccount(int delta)
    {
        if (_accounts.Count < 2)
        {
            return;
        }

        int current = 0;
        for (int i = 0; i < _accounts.Count; i++)
        {
            if (string.Equals(_accounts[i].EmailAddress, _activeAccount.EmailAddress, StringComparison.OrdinalIgnoreCase)
                && _accounts[i].IsMbox == _activeAccount.IsMbox)
            {
                current = i;
                break;
            }
        }

        MailAccount next = _accounts[(current + delta + _accounts.Count) % _accounts.Count];
        SwitchToAccount(next);
        SetStatusNotification($"Account {((current + delta + _accounts.Count) % _accounts.Count) + 1}/{_accounts.Count}: {next.EmailAddress}");
    }

    /// <summary>
    /// Opens the modal Account Picker overlay.
    /// </summary>
    private void OpenAccountPicker(bool isStartupFallback)
    {
        _isStartupAccountPicker = isStartupFallback;
        _accounts = _accountResolver.DiscoverAccounts();

        var options = new List<(string Key, string Label, string Subtitle)>(_accounts.Count);
        foreach (MailAccount acct in _accounts)
        {
            options.Add((acct.EmailAddress, acct.EmailAddress, acct.MaildirPath));
        }

        _overlayPickerView.Open("Select Maildir Account", options, _activeAccount.EmailAddress);
        _currentMode = MODE_ACCOUNT_PICKER;
    }

    /// <summary>
    /// Opens the modal Folder Picker overlay listing all folders of the active account.
    /// </summary>
    private void OpenFolderPicker()
    {
        IReadOnlyList<MailFolderInfo> folders = _maildirService.ListFolders(_activeAccount);
        var options = new List<(string Key, string Label, string Subtitle)>(folders.Count + 1);

        foreach (MailFolderInfo folder in folders)
        {
            string subtitle = folder.UnreadCount > 0
                ? $"{folder.TotalCount} messages, {folder.UnreadCount} unread"
                : $"{folder.TotalCount} messages";
            options.Add((folder.Key, folder.DisplayName, subtitle));
        }

        options.Add((MailFolderInfo.CREATE_NEW_KEY, "+ Create New Folder...", "Press 'n' or Enter to create"));

        _overlayPickerView.Open($"Folders — {_activeAccount.EmailAddress}", options, _activeFolderKey, "Use ↑/↓ to select, Enter to open, n:New Folder, Esc to cancel");
        _currentMode = MODE_FOLDER_PICKER;
    }

    /// <summary>
    /// Handles keyboard input in the Folder Picker modal overlay.
    /// </summary>
    private void HandleFolderPickerKey(ConsoleKeyInfo keyInfo)
    {
        if (keyInfo.Key == ConsoleKey.Escape || keyInfo.Key == ConsoleKey.Backspace)
        {
            _currentMode = MODE_INBOX;
            return;
        }

        if (keyInfo.KeyChar == 'q' || keyInfo.KeyChar == 'Q')
        {
            _isRunning = false;
            return;
        }

        if (keyInfo.KeyChar == 'n' || keyInfo.KeyChar == 'N' || keyInfo.KeyChar == 'c' || keyInfo.KeyChar == 'C')
        {
            StartCreateFolderPrompt();
            return;
        }

        if (keyInfo.Key == ConsoleKey.UpArrow)
        {
            _overlayPickerView.MoveSelection(-1);
            return;
        }

        if (keyInfo.Key == ConsoleKey.DownArrow)
        {
            _overlayPickerView.MoveSelection(1);
            return;
        }

        if (keyInfo.Key == ConsoleKey.Enter && _overlayPickerView.SelectedKey is not null)
        {
            string key = _overlayPickerView.SelectedKey;
            if (string.Equals(key, MailFolderInfo.CREATE_NEW_KEY, StringComparison.Ordinal))
            {
                StartCreateFolderPrompt();
                return;
            }

            IReadOnlyList<MailFolderInfo> folders = _maildirService.ListFolders(_activeAccount);
            MailFolderInfo? chosen = folders.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.Ordinal));
            OpenFolder(key, chosen?.DisplayName ?? key);
        }
    }

    /// <summary>
    /// Starts the interactive status-bar prompt to create a new mail folder.
    /// </summary>
    private void StartCreateFolderPrompt()
    {
        _newFolderInput = string.Empty;
        _currentMode = MODE_CREATE_FOLDER;
    }

    /// <summary>
    /// Handles keyboard input during new folder name entry.
    /// </summary>
    private void HandleCreateFolderKey(ConsoleKeyInfo keyInfo)
    {
        if (keyInfo.Key == ConsoleKey.Escape)
        {
            OpenFolderPicker();
            return;
        }

        if (keyInfo.Key == ConsoleKey.Backspace)
        {
            if (_newFolderInput.Length > 0)
            {
                _newFolderInput = _newFolderInput.Substring(0, _newFolderInput.Length - 1);
            }

            return;
        }

        if (keyInfo.Key == ConsoleKey.Enter)
        {
            string folderName = _newFolderInput.Trim();
            if (string.IsNullOrWhiteSpace(folderName))
            {
                SetStatusNotification("Folder creation cancelled (empty name).");
                OpenFolderPicker();
                return;
            }

            bool created = _maildirService.CreateFolder(_activeAccount, folderName, out string? error);
            if (created)
            {
                string key = _activeAccount.IsMbox
                    ? $"MBOX:{folderName}"
                    : "." + folderName.TrimStart('.');
                OpenFolder(key, folderName);
                SetStatusNotification($"Created and opened folder '{folderName}'.");
            }
            else
            {
                SetStatusNotification($"Failed to create folder: {error}");
                OpenFolderPicker();
            }

            return;
        }

        if (!char.IsControl(keyInfo.KeyChar) && _newFolderInput.Length < 32)
        {
            _newFolderInput += keyInfo.KeyChar;
        }
    }

    /// <summary>
    /// Opens the modal picker allowing the user to choose a destination folder to move the current mail into.
    /// </summary>
    private void OpenMovePicker()
    {
        IReadOnlyList<MailFolderInfo> folders = _maildirService.ListFolders(_activeAccount);
        var options = new List<(string Key, string Label, string Subtitle)>(folders.Count);

        foreach (MailFolderInfo folder in folders)
        {
            options.Add((folder.Key, folder.DisplayName, $"{folder.TotalCount} messages"));
        }

        string title = _mailsToMove.Count > 1
            ? $"Move {_mailsToMove.Count} Mails to Folder"
            : "Move Mail to Folder";
        _overlayPickerView.Open(title, options, _activeFolderKey, "Use ↑/↓ to select destination folder, Enter to move, Esc to cancel");
        _currentMode = MODE_MOVE_PICKER;
    }

    /// <summary>
    /// Handles keyboard input in the Move Mail destination folder picker.
    /// </summary>
    private void HandleMovePickerKey(ConsoleKeyInfo keyInfo)
    {
        if (keyInfo.Key == ConsoleKey.Escape || keyInfo.Key == ConsoleKey.Backspace)
        {
            _currentMode = _modeBeforeMove;
            return;
        }

        if (keyInfo.KeyChar == 'q' || keyInfo.KeyChar == 'Q')
        {
            _isRunning = false;
            return;
        }

        if (keyInfo.Key == ConsoleKey.UpArrow)
        {
            _overlayPickerView.MoveSelection(-1);
            return;
        }

        if (keyInfo.Key == ConsoleKey.DownArrow)
        {
            _overlayPickerView.MoveSelection(1);
            return;
        }

        if (keyInfo.Key == ConsoleKey.Enter && _overlayPickerView.SelectedKey is not null && _mailsToMove.Count > 0)
        {
            string destKey = _overlayPickerView.SelectedKey;
            IReadOnlyList<MailItem> targets = _mailsToMove;
            _mailsToMove = Array.Empty<MailItem>();

            int movedCount = _maildirService.MoveMails(targets, _activeAccount, destKey, out string? error);
            if (movedCount > 0)
            {
                string destName = _maildirService.ListFolders(_activeAccount).FirstOrDefault(f => f.Key == destKey)?.DisplayName ?? destKey;
                if (targets.Count == 1)
                {
                    SetStatusNotification($"Moved mail #{targets[0].SequentialId} to {destName}.");
                }
                else if (movedCount == targets.Count)
                {
                    SetStatusNotification($"Moved {movedCount} mail(s) to {destName}.");
                }
                else
                {
                    SetStatusNotification($"Moved {movedCount}/{targets.Count} mail(s) to {destName}. ({error})");
                }

                if (_modeBeforeMove == MODE_INBOX)
                {
                    _inboxView.ClearSelection();
                }

                _currentMode = MODE_INBOX;
                ReloadActiveMailbox();
            }
            else
            {
                SetStatusNotification($"Move failed: {error}");
                _currentMode = _modeBeforeMove;
            }
        }
    }

    /// <summary>
    /// Switches the list view to another folder of the active account.
    /// </summary>
    /// <param name="folderKey">The folder key.</param>
    /// <param name="displayName">The folder display name.</param>
    private void OpenFolder(string folderKey, string displayName)
    {
        _activeFolderKey = folderKey;
        _activeFolderName = displayName;
        _inboxView.SelectedIndex = 0;
        _inboxView.ClearSelection();
        _inboxView.ClearIdPrompt();
        _displayItems = Array.Empty<MailItem>();
        ReloadActiveMailbox();
        SetupWatchersForAccount(_activeAccount);
        _currentMode = MODE_INBOX;
    }

    /// <summary>
    /// Opens the modal Theme Picker overlay.
    /// </summary>
    private void OpenThemePicker()
    {
        IReadOnlyDictionary<string, ColorTheme> themes = _themeManager.GetAvailableThemes();
        var options = new List<(string Key, string Label, string Subtitle)>(themes.Count);

        foreach (KeyValuePair<string, ColorTheme> kvp in themes.OrderBy(k => k.Value.Name, StringComparer.OrdinalIgnoreCase))
        {
            options.Add((kvp.Key, kvp.Value.Name, $"({kvp.Key}.json)"));
        }

        _overlayPickerView.Open("Select Color Scheme", options, _themeManager.CurrentThemeKey);
        _currentMode = MODE_THEME_PICKER;
    }

    /// <summary>
    /// Switches the active Maildir account, reloads messages, and configures live FileSystemWatchers.
    /// </summary>
    private void SwitchToAccount(MailAccount account)
    {
        _activeAccount = account;
        _activeFolderKey = MailFolderInfo.INBOX_KEY;
        _activeFolderName = "Inbox";
        _inboxView.SelectedIndex = 0;
        _inboxView.ClearSelection();
        _inboxView.ClearIdPrompt();
        ReloadActiveMailbox();
        SetupWatchersForAccount(account);
    }

    /// <summary>
    /// Reloads inbox and sent messages from disk and rebuilds the threaded display list while preserving selection.
    /// </summary>
    private void ReloadActiveMailbox()
    {
        string? previouslySelectedMessageId = null;
        if (_displayItems.Count > 0 && _inboxView.SelectedIndex >= 0 && _inboxView.SelectedIndex < _displayItems.Count)
        {
            previouslySelectedMessageId = _displayItems[_inboxView.SelectedIndex].MessageId;
        }

        if (string.Equals(_activeFolderKey, MailFolderInfo.INBOX_KEY, StringComparison.Ordinal))
        {
            IReadOnlyList<MailItem> inboxItems = _maildirService.LoadMailboxItems(_activeAccount, out IReadOnlyList<MailItem> sentItems);
            _displayItems = _threadBuilder.BuildThreadedDisplayList(inboxItems, sentItems);
        }
        else
        {
            IReadOnlyList<MailItem> folderItems = _maildirService.LoadFolderItems(_activeAccount, _activeFolderKey);
            _displayItems = _threadBuilder.BuildThreadedDisplayList(folderItems, Array.Empty<MailItem>());
        }

        if (!string.IsNullOrEmpty(previouslySelectedMessageId))
        {
            for (int i = 0; i < _displayItems.Count; i++)
            {
                if (string.Equals(_displayItems[i].MessageId, previouslySelectedMessageId, StringComparison.OrdinalIgnoreCase))
                {
                    _inboxView.SelectedIndex = i;
                    break;
                }
            }
        }

        _inboxView.ClampSelection(_displayItems.Count);
        _inboxView.PruneSelection(_displayItems);
    }

    /// <summary>
    /// Sets up <see cref="FileSystemWatcher"/> instances on the active Maildir subdirectories for live inbox updates.
    /// </summary>
    private void SetupWatchersForAccount(MailAccount account)
    {
        DisposeWatchers();

        if (account.IsMbox)
        {
            string targetPath;
            if (string.Equals(_activeFolderKey, MailFolderInfo.ARCHIVE_KEY, StringComparison.Ordinal))
            {
                targetPath = Path.Combine(account.UserHome, "mbox");
            }
            else if (string.Equals(_activeFolderKey, MailFolderInfo.TRASH_KEY, StringComparison.Ordinal))
            {
                string appDataDir = Path.Combine(account.UserHome, ".nightpost");
                targetPath = Path.Combine(appDataDir, "trash.mbox");
            }
            else if (_activeFolderKey.StartsWith("MBOX:", StringComparison.Ordinal))
            {
                string name = _activeFolderKey.Substring(5);
                string appDataDir = Path.Combine(account.UserHome, ".nightpost");
                targetPath = Path.Combine(appDataDir, "folders", $"{name}.mbox");
            }
            else
            {
                targetPath = account.MaildirPath;
            }

            string? targetDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(targetDir) && Directory.Exists(targetDir))
            {
                try
                {
                    var watcher = new FileSystemWatcher(targetDir, Path.GetFileName(targetPath))
                    {
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                        EnableRaisingEvents = true
                    };

                    watcher.Changed += OnMaildirFileChanged;
                    watcher.Created += OnMaildirFileChanged;
                    watcher.Renamed += OnMaildirFileChanged;
                    _watchers.Add(watcher);
                }
                catch (Exception)
                {
                    // Ignore watcher setup errors if inotify limits are reached.
                }
            }

            return;
        }

        string[] watchDirs = new[]
        {
            Path.Combine(account.MaildirPath, "new"),
            Path.Combine(account.MaildirPath, "cur"),
            Path.Combine(account.MaildirPath, ".Sent", "cur")
        }.Concat(string.Equals(_activeFolderKey, MailFolderInfo.INBOX_KEY, StringComparison.Ordinal)
            ? Array.Empty<string>()
            : new[]
            {
                Path.Combine(account.MaildirPath, _activeFolderKey, "new"),
                Path.Combine(account.MaildirPath, _activeFolderKey, "cur")
            }).ToArray();

        foreach (string dir in watchDirs)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            try
            {
                var watcher = new FileSystemWatcher(dir)
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
                    EnableRaisingEvents = true
                };

                watcher.Created += OnMaildirFileChanged;
                watcher.Deleted += OnMaildirFileChanged;
                watcher.Renamed += OnMaildirFileChanged;

                _watchers.Add(watcher);
            }
            catch (Exception)
            {
                // Ignore watcher setup errors if inotify limits are reached.
            }
        }
    }

    /// <summary>
    /// Signals the main loop that the Maildir contents changed on disk.
    /// </summary>
    private void OnMaildirFileChanged(object sender, FileSystemEventArgs e)
    {
        _reloadPending = true;
    }

    /// <summary>
    /// Disposes all active <see cref="FileSystemWatcher"/> instances.
    /// </summary>
    private void DisposeWatchers()
    {
        foreach (FileSystemWatcher watcher in _watchers)
        {
            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            catch (Exception)
            {
                // Ignore disposal exceptions.
            }
        }

        _watchers.Clear();
    }

    /// <summary>
    /// Displays a transient notification message in the bottom status bar for 4 seconds.
    /// </summary>
    private void SetStatusNotification(string message)
    {
        _transientStatusMessage = message;
        _transientStatusExpiry = DateTimeOffset.UtcNow.AddSeconds(4);
    }

    /// <summary>
    /// Switches the terminal to the alternate screen buffer and hides the cursor.
    /// </summary>
    private static void EnterAlternateScreen()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.TreatControlCAsInput = false;
        Console.CancelKeyPress += (_, _) =>
        {
            ExitAlternateScreen();
        };

        Console.Out.Write("\x1b[?1049h\x1b[?25l\x1b[2J\x1b[H");
        Console.Out.Flush();
    }

    /// <summary>
    /// Restores the primary terminal screen buffer, cursor visibility, and default colors.
    /// </summary>
    private static void ExitAlternateScreen()
    {
        try
        {
            Console.Out.Write("\x1b[0m\x1b[?25h\x1b[?1049l");
            Console.Out.Flush();
        }
        catch (Exception)
        {
            // Ignore errors during shutdown.
        }
    }

    /// <summary>
    /// Safely reads the current terminal width with a sensible fallback.
    /// </summary>
    private static int SafeWindowWidth()
    {
        try
        {
            return Console.WindowWidth > 0 ? Console.WindowWidth : 100;
        }
        catch (Exception)
        {
            return 100;
        }
    }

    /// <summary>
    /// Safely reads the current terminal height with a sensible fallback.
    /// </summary>
    private static int SafeWindowHeight()
    {
        try
        {
            return Console.WindowHeight > 0 ? Console.WindowHeight : 30;
        }
        catch (Exception)
        {
            return 30;
        }
    }
}
