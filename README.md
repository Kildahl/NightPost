<div align="center">
<p>
  <!--a href="https://github.com/Kildahl/NightPost/actions/workflows/ci.yml"><img src="https://github.com/Kildahl/NightPost/actions/workflows/ci.yml/badge.svg" alt="CI" /></a-->
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/platform-Linux-FCC624?logo=linux&logoColor=black" alt="Platform" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-00BCD4.svg" alt="License: MIT" /></a>
</p>


  <img src="docs/assets/nightpost-logo.png" alt="NightPost"/>

<br />
<h1> Terminal Mail Client for your linux mails </h1>

<img src="docs/assets/nightpost-demo.gif" alt="NightPost Demo" width=80%/>


</div>
<br>

Built for Linux mail servers with full conversation threading, multi-account auto-discovery, and dual **Maildir++** / **mbox** support:
 - **Maildir++**: Stores each email as an individual file across `new/`, `cur/`, and `tmp/` directories (commonly used by Postfix and Dovecot virtual mailboxes).
 - **mbox**: Stores emails sequentially in a single mailbox file (commonly used for local system spools like `/var/mail/mail` and `~/mbox`).


## Features

- **Terminal User Interface**: Atomic, flicker-free rendering with customizable color themes.
- **Full Conversation Threading**: Automatically groups related emails using standard `Message-ID`, `In-Reply-To`, and `References` headers, displaying chronological reply trees with visual connectors (`└─ `).
- **Dual Maildir++ & mbox Engine**:
  - **Maildir++**: Native support for virtual domains (`new/`, `cur/`, `tmp/`, `.Trash`, `.Sent`, and custom folders).
  - **mbox Spools**: Full support for system user spools (`/var/mail/mail`), user archives (`~/mbox`), dedicated trash (`~/.nightpost/trash.mbox`), and custom mbox folders (`~/.nightpost/folders/*.mbox`).
- **Multi-Account Auto-Discovery**: Automatically resolves available accounts from `/var/mail/vhosts`, `/etc/aliases`, `$MAIL`, `/var/mail`, `/var/spool/mail`, and the current Linux session user.
- **Fast Numeric Jump-to-ID**: Quickly jump to any email in large inboxes simply by typing its sequential numeric ID (`0`-`9`).
- **Rich Message Reader**: Formatted headers, automatic HTML-to-plaintext conversion, attachment viewer with direct export to disk (`s`), and word wrapping.
- **Integrated Composer**: Compose new emails (`n`) or reply (`r`), delivered locally via `sendmail`.
- **Wide Unicode & Emoji Alignment**: Built-in Unicode character width engine ensuring emojis (such as `✅` or `🍺`) align cleanly in table columns.


## Screenshots & Themes

| Blade Runner 2049 (Default) | LAPD K-Baseline Cyan |
| :---: | :---: |
| ![Blade Runner 2049 Inbox](docs/assets/inbox-bladerunner2049.png) | ![LAPD K-Baseline Cyan](docs/assets/theme-lapd-baseline.png) |

| Las Vegas 2049 Amber | Message Reader & Composer |
| :---: | :---: |
| ![Las Vegas 2049 Amber](docs/assets/theme-lasvegas-amber.png) | ![Message Reader](docs/assets/reader-view.png) |

## Quick Start

### Running NightPost
If installed system-wide:
```bash
# Launch interactive TUI for default account
nightpost

# Or use the fast 2-letter alias:
np

# Open a specific account directly:
np joi@wallace.com

# List discovered accounts and message summaries without opening the TUI:
np --list
```

## Keyboard Shortcuts

### Inbox View
| Key | Action |
| :--- | :--- |
| `↑` / `↓` | Move selection up or down |
| `0`–`9` | Type numeric ID to jump directly to any mail |
| `Enter` | Open selected email |
| `m` | Move selected email to another folder (Archive, Trash, or custom folder) |
| `n` | Compose a new email |
| `d` / `Delete` | Move email to Trash (or permanently delete if already in Trash) |
| `Tab` | Switch to next discovered email account |
| `f` | Open folder selector / create new folders |
| `a` | Open account switcher overlay |
| `t` | Open theme picker overlay |
| `q` / `Esc` | Quit NightPost |

### Message Reader View
| Key | Action |
| :--- | :--- |
| `↑` / `↓` | Scroll message body |
| `r` | Reply to current message |
| `m` | Move message to folder |
| `s` | Save attachments to a directory |
| `d` / `Delete` | Delete current message |
| `Esc` / `Backspace` | Return to Inbox |
| `q` | Quit NightPost |


## Installation & Building from Source

### Pre-built Releases
> [!TIP]
> Pre-built, self-contained binaries (no `.NET` runtime required) are available on the **[Releases](releases)** page:
> - **Debian / Ubuntu (`.deb`)**: Download `nightpost_<version>_amd64.deb` and install with:
>   ```bash
>   sudo apt install ./nightpost_<version>_amd64.deb
>   ```
>   *(Installs `nightpost`, `np`, `/etc/nightpost/themes/`, and `/etc/nightpost/config.json`.)*
> - **Generic Linux (`x64` `.tar.gz`)**: Download `nightpost-v<version>-linux-x64.tar.gz`, extract it, and run `./nightpost`.

### Prerequisites
- Linux (`x86_64` or `arm64`)
- [.NET 10.0 SDK or Runtime](https://dotnet.microsoft.com/download) for building local

### Build & Deploy
```bash
# Clone the repository
git clone https://github.com/Kildahl/NightPost.git
cd NightPost

# Build and run tests
dotnet build NightPost.sln -c Release
dotnet test NightPost.sln -c Release

# Publish binaries
sudo dotnet publish src/NightPost/NightPost.csproj -c Release -o /opt/nightpost

# Install bundled themes and default configuration
sudo mkdir -p /etc/nightpost/themes
sudo cp themes/*.json /etc/nightpost/themes/
sudo cp config.json /etc/nightpost/config.json

# Create convenient symlinks
sudo ln -sf /opt/nightpost/nightpost /usr/local/bin/nightpost
sudo ln -sf /opt/nightpost/nightpost /usr/local/bin/np
```

## Configuration

Configuration is loaded from `~/.config/nightpost/config.json` or `/etc/nightpost/config.json`:

```json
{
  "ActiveTheme": "bladerunner2049",
  "ThemesDirectory": "/etc/nightpost/themes",
  "DefaultAccount": "",
  "VhostsRootPath": "/var/mail/vhosts",
  "RootMboxPath": "/var/mail/mail",
  "AliasesFilePath": "/etc/aliases",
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

### Themes
Themes live in `/etc/nightpost/themes/` (or `~/.config/nightpost/themes/`) as simple JSON files:
- `bladerunner2049.json` (Default dark cyber-noir)
- `lapd-baseline.json` (Cool cyan / navy terminal)
- `lasvegas-amber.json` (Warm monochromatic amber terminal)
- `light.json` (High-contrast Daylight Paper light theme)
- `matrix.json` (Classic CRT phosphor green Matrix theme)
- `norton-commander.json` (Classic DOS royal blue & yellow Norton Commander theme)


## License
Licensed under the [MIT License](LICENSE).
