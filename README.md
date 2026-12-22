<div align="center">
  <img src="docs/assets/nightpost-logo.png" alt="NightPost — Linux Terminal Mail Client (TUI) Logo" width="520" />

  <h1>Modern Linux Terminal Mail Client for Maildir++ &amp; mbox</h1>

  <p>
    Read, thread, and send local server email with zero IMAP setup — built for <strong>Postfix</strong>, <strong>Dovecot</strong>, and <strong>Linux system mail spools</strong>.
  </p>

  <p>
    <a href="https://github.com/Kildahl/NightPost/actions/workflows/ci.yml"><img src="https://github.com/Kildahl/NightPost/actions/workflows/ci.yml/badge.svg" alt="CI Status" /></a>
    <img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 10.0" />
    <img src="https://img.shields.io/badge/platform-Linux%20x64%20%7C%20arm64-FCC624?logo=linux&logoColor=black" alt="Linux x64 and arm64" />
    <img src="https://img.shields.io/badge/UI-24--bit%20TrueColor%20TUI-00E5FF" alt="24-bit TrueColor TUI" />
    <img src="https://img.shields.io/badge/storage-Maildir%2B%2B%20%7C%20mbox-FF8F00" alt="Maildir++ and mbox" />
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-00BCD4.svg" alt="License: MIT" /></a>
  </p>

  <p>
    <a href="#key-features">Features</a> &nbsp;&bull;&nbsp;
    <a href="#installation">Installation</a> &nbsp;&bull;&nbsp;
    <a href="#quick-start">Quick Start</a> &nbsp;&bull;&nbsp;
    <a href="#themes--screenshots">Themes &amp; Screenshots</a> &nbsp;&bull;&nbsp;
    <a href="#keyboard-shortcuts">Shortcuts</a> &nbsp;&bull;&nbsp;
    <a href="#configuration">Configuration</a>
  </p>

  <br />

  <img src="docs/assets/nightpost-demo.gif" alt="NightPost Linux TUI email client demo showing RFC 5322 conversation threading, account switching, mail composer, and live theme switching" width="88%" />
</div>

<br />

<a id="why-nightpost"></a>
## Why NightPost?

**NightPost** (`nightpost` / `np`) is a lightweight, zero-configuration **Linux terminal email client (TUI)** designed for system administrators, self-hosters, and developers running mail servers or inspecting local spools. Built as a modern alternative to **`mail` / `mailx` (`bsd-mailx`, `s-nail`)**, **`Mutt` / `NeoMutt`**, **`Alpine`**, and **`aerc`**, NightPost reads **Maildir++** trees and **mbox** files directly from disk — giving you instant conversation threading, multi-account switching, HTML-to-text rendering, and live 24-bit TrueColor themes over SSH with zero IMAP/POP3 daemons required.

| Format | Typical Linux Setup | Supported Paths &amp; Features |
| :--- | :--- | :--- |
| **Maildir++** | Postfix &amp; Dovecot virtual domains, `~/Maildir` | `/var/mail/vhosts/<domain>/<user>/Maildir` (`new/`, `cur/`, `tmp/`, `.Sent`, `.Trash`, custom folders) |
| **mbox** | Local system, cron &amp; daemon mail spools | `/var/mail/<user>`, `/var/spool/mail/<user>`, `$MAIL`, `~/mbox`, `~/.nightpost/trash.mbox`, `~/.nightpost/folders/*.mbox` |

### Modern Alternative to Classic Linux Mail Clients

| Client | Focus | Setup Required | Local Maildir++ &amp; mbox Experience |
| :--- | :--- | :--- | :--- |
| **NightPost (`np`)** | Modern 24-bit TrueColor TUI for local server &amp; spool mail | **Zero config** (auto-discovers accounts &amp; folders) | Native Maildir++ &amp; mbox, live themes, RFC 5322 threading, HTML-to-text |
| **`mail` / `mailx` / `s-nail`** | Classic POSIX line-mode CLI reader &amp; scripting | Minimal | Line-mode only — no interactive TUI or visual thread tree |
| **`Mutt` / `NeoMutt`** | Power-user keyboard-driven mail client | Extensive `.muttrc` configuration | Supported, requires manual account &amp; folder config |
| **`Alpine`** | Classic menu-driven terminal client | Interactive setup menus | Supported, legacy interface &amp; styling |
| **`aerc`** | Multi-protocol async terminal client (IMAP/JMAP/Maildir) | `accounts.conf` + `aerc.conf` | Maildir supported via config; not focused on zero-config local mbox spools |

<a id="key-features"></a>
## Key Features

- **24-bit TrueColor Terminal UI**: Atomic, flicker-free double-buffered ANSI rendering with 6 bundled color themes switchable live (`t`).
- **Full RFC 5322 Conversation Threading**: Groups related messages via `Message-ID`, `In-Reply-To`, and `References` headers into chronological reply trees (`└─ `), merging sent replies directly into threads.
- **Zero-Config Account Auto-Discovery**: Automatically resolves mailboxes from `/var/mail/vhosts`, `/etc/aliases`, `$MAIL`, `/var/mail`, `/var/spool/mail`, and `~/Maildir` with read-permission filtering and dynamic `vmail` UID/GID lookup from `/etc/passwd`.
- **Fast Multi-Selection &amp; Bulk Actions**: Range-select with `Shift+↑/↓/PgUp/PgDn/Home/End`, toggle individual mails with `Space`/`Ins`, select entire conversation threads (`c`), or select all (`Ctrl+A`) to batch delete, move, or mark read/unread (`u`) — with single-write mbox safety.
- **Fast Numeric Jump-to-ID**: Type any sequential message ID (`0`–`9`) to jump straight to an email in large inboxes.
- **Rich Message Reader &amp; Selective Attachment Export**: Clean envelope headers, automatic HTML-to-plaintext conversion, word wrapping, and attachment export (`s` with a multi-select picker when a mail has multiple attachments).
- **Integrated Mail Composer**: Compose (`n`) or reply (`r`) with automatic quote formatting, `/etc/mailname` sender domain qualification for bare local users (such as `root`), and local delivery via `sendmail`.
- **Wide Unicode &amp; Emoji Alignment**: Built-in display-width engine ensuring emojis (such as `✅` or `🍺`) and multi-byte UTF-8 subjects never misalign table columns.

<a id="installation"></a>
## Installation

### Option 1: Pre-built Releases (Recommended)

> [!TIP]
> Pre-built, self-contained **Linux x64** binaries (no `.NET` runtime required) are available on the **[Releases](releases)** page:
> - **Debian / Ubuntu (`.deb`)**:
>   ```bash
>   sudo apt install ./nightpost_<version>_amd64.deb
>   ```
>   *(Installs `/usr/bin/nightpost`, the `/usr/bin/np` alias, `/etc/nightpost/themes/`, and `/etc/nightpost/config.json`.)*
> - **Portable Linux Archive (`.tar.gz`)**:
>   ```bash
>   tar -xzf nightpost-v<version>-linux-x64.tar.gz
>   cd nightpost-v<version>-linux-x64
>   ./nightpost
>   ```

### Option 2: Build from Source

#### Prerequisites
- Linux (`x86_64` or `arm64`)
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download) (to build from source)
- Optional local MTA providing `/usr/sbin/sendmail` (Postfix, Exim, Sendmail, or msmtp) for sending outbound mail

#### Build &amp; Deploy
```bash
# Clone the repository
git clone https://github.com/Kildahl/NightPost.git
cd NightPost

# Build and run the unit test suite
dotnet build NightPost.sln -c Release
dotnet test NightPost.sln -c Release

# Publish binaries
sudo dotnet publish src/NightPost/NightPost.csproj -c Release -o /opt/nightpost

# Install bundled themes and default configuration
sudo mkdir -p /etc/nightpost/themes
sudo cp themes/*.json /etc/nightpost/themes/
sudo cp config.json /etc/nightpost/config.json

# Create system-wide symlinks
sudo ln -sf /opt/nightpost/nightpost /usr/local/bin/nightpost
sudo ln -sf /opt/nightpost/nightpost /usr/local/bin/np
```

<a id="quick-start"></a>
## Quick Start

```bash
# Launch interactive TUI (auto-detects account or opens switcher)
nightpost

# Or use the fast 2-letter alias
np

# Open a specific account directly
np joi@wallace.com

# List discovered accounts and threaded inbox preview without opening the TUI
np --list

# Display CLI usage and flags
np --help
```

<a id="themes--screenshots"></a>
## Themes &amp; Screenshots

### Views — Reader &amp; Integrated Composer

| Message Reader View | Integrated Mail Composer |
| :---: | :---: |
| ![NightPost Message Reader showing email headers and plaintext body](docs/assets/reader-view.png) | ![NightPost Mail Composer view for writing and sending email in the terminal](docs/assets/compose-view.png) |

### 6 Bundled Color Themes

Switch between any color scheme live inside the TUI by pressing `t`:

| Blade Runner 2049 (`bladerunner2049.json`) | LAPD K-Baseline Cyan (`lapd-baseline.json`) |
| :---: | :---: |
| ![NightPost Blade Runner 2049 default dark cyber-noir inbox theme](docs/assets/inbox-bladerunner2049.png) | ![NightPost LAPD K-Baseline Cyan terminal mail theme](docs/assets/theme-lapd-baseline.png) |

| Las Vegas 2049 Amber (`lasvegas-amber.json`) | Daylight Paper (`light.json`) |
| :---: | :---: |
| ![NightPost Las Vegas 2049 warm amber terminal mail theme](docs/assets/theme-lasvegas-amber.png) | ![NightPost Daylight Paper high-contrast light terminal mail theme](docs/assets/theme-daylight-paper.png) |

| Matrix Phosphor (`matrix.json`) | Norton Commander (`norton-commander.json`) |
| :---: | :---: |
| ![NightPost Matrix Phosphor green CRT terminal mail theme](docs/assets/theme-matrix-phosphor.png) | ![NightPost Norton Commander classic DOS blue terminal mail theme](docs/assets/theme-norton-commander.png) |

<a id="keyboard-shortcuts"></a>
## Keyboard Shortcuts

### Inbox View
| Key | Action |
| :--- | :--- |
| `↑` / `↓` | Move selection up or down (clears a `Shift` range; keeps `Space`/`Ins` marks) |
| `Shift+↑/↓` / `PgUp` / `PgDn` / `Home` / `End` | Range-select contiguous emails |
| `Space` / `Ins` | Toggle selection mark on the current email |
| `c` | Toggle selection of the entire conversation thread |
| `Ctrl+A` | Select all emails / clear selection |
| `0`–`9` | Type numeric ID to jump directly to any mail |
| `Enter` | Open selected email |
| `u` | Toggle read / unread on selected email(s) |
| `m` | Move selected email(s) to another folder (Archive, Trash, or custom folder) |
| `d` / `Delete` | Move selected email(s) to Trash (or permanently delete if already in Trash) |
| `n` | Compose a new email |
| `Tab` | Switch to next discovered email account |
| `f` | Open folder selector / create new folders |
| `a` | Open account switcher overlay |
| `t` | Open theme picker overlay |
| `Esc` | Clear active selection, return to Inbox, or quit |
| `q` | Quit NightPost |

### Message Reader View
| Key | Action |
| :--- | :--- |
| `↑` / `↓` | Scroll message body |
| `r` | Reply to current message |
| `m` | Move message to folder |
| `s` | Save attachment (opens multi-select picker when 2+ attachments are present) |
| `d` / `Delete` | Delete current message |
| `Esc` / `Backspace` | Return to Inbox |
| `q` | Quit NightPost |

### Attachment Picker Overlay
| Key | Action |
| :--- | :--- |
| `↑` / `↓` | Move highlight |
| `Shift+↑` / `↓` | Range-select attachments |
| `Space` / `Ins` | Check or uncheck the highlighted attachment |
| `Ctrl+A` | Toggle all attachments on or off |
| `Enter` | Continue to save-directory prompt with selected attachments |
| `Esc` / `Backspace` | Cancel and return to Message Reader |

### Mail Composer View
| Key | Action |
| :--- | :--- |
| `Tab` / `Shift+Tab` | Move between `To`, `Cc`, `Subject`, `Body`, `Send`, and `Cancel` |
| `←` / `→` | Toggle between `Send` and `Cancel` buttons (when focused on buttons) |
| `Ctrl+S` | Send email immediately via local `sendmail` |
| `Enter` / `Space` | Activate `Send` or `Cancel` (when focused on buttons) |
| `Esc` | Discard draft and return |

<a id="configuration"></a>
## Configuration

NightPost checks `~/.config/nightpost/config.json` first, then falls back to `/etc/nightpost/config.json`:

```json
{
  "ActiveTheme": "bladerunner2049",
  "ThemesDirectory": "/etc/nightpost/themes",
  "DefaultAccount": "",
  "VhostsRootPath": "/var/mail/vhosts",
  "RootMboxPath": "/var/mail/mail",
  "AliasesFilePath": "/etc/aliases",
  "MailnameFilePath": "/etc/mailname",
  "SendmailPath": "/usr/sbin/sendmail",
  "VmailUid": -1,
  "VmailGid": -1,
  "DefaultAttachmentsSaveDirectory": "",
  "DisplayNames": {
    "root": "root (System Spool)",
    "joi@wallace.com": "Joi"
  }
}
```

### Configuration Options

| Setting | Default | Description |
| :--- | :--- | :--- |
| `ActiveTheme` | `"bladerunner2049"` | Active color theme filename stem (`themes/*.json`) |
| `ThemesDirectory` | `"/etc/nightpost/themes"` | Directory scanned for JSON theme files (also searches `~/.config/nightpost/themes`) |
| `DefaultAccount` | `""` | Account opened automatically on startup (`""` auto-detects or prompts) |
| `VhostsRootPath` | `"/var/mail/vhosts"` | Root directory for virtual domain Maildir++ accounts |
| `RootMboxPath` | `"/var/mail/mail"` | Primary system mbox spool path |
| `AliasesFilePath` | `"/etc/aliases"` | System mail aliases file used during account discovery |
| `MailnameFilePath` | `"/etc/mailname"` | Mail domain file used to qualify bare local sender names (falls back to hostname) |
| `SendmailPath` | `"/usr/sbin/sendmail"` | Local MTA binary path used to transmit composed emails |
| `VmailUid` / `VmailGid` | `-1` | Target UID/GID when writing Maildir files as `root` (`-1` auto-detects `vmail` from `/etc/passwd`) |
| `DefaultAttachmentsSaveDirectory` | `""` | Pre-filled export path when saving attachments (`""` defaults to user home directory) |
| `DisplayNames` | `{"root": "root (System Spool)"}` | Map of email addresses/accounts to friendly sender display names |

<a id="license"></a>
## License

Released under the [MIT License](LICENSE). Copyright &copy; Jacob Kildahl Lauritsen.
