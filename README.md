<!-- Improved compatibility of back to top link: See: https://github.com/othneildrew/Best-README-Template/pull/73 -->
<a id="readme-top"></a>

<!-- PROJECT SHIELDS -->
[![Contributors][contributors-shield]][contributors-url]
[![Forks][forks-shield]][forks-url]
[![Stargazers][stars-shield]][stars-url]
[![Issues][issues-shield]][issues-url]
[![MIT License][license-shield]][license-url]
[![CI][ci-shield]][ci-url]



<!-- PROJECT LOGO -->
<br />
<div align="center">
  <a href="https://github.com/Kildahl/NightPost">
    <img src="docs/assets/nightpost-logo.png" alt="NightPost Logo" width="460">
  </a>

  <p align="center">
    A sleek, 24-bit TrueColor terminal mail client for Linux — crafted with a cyber-noir <strong>Blade Runner 2049</strong> aesthetic, full conversation threading, multi-account auto-discovery, and dual Maildir++ / mbox support.
    <br />
    <a href="#usage"><strong>Explore the docs »</strong></a>
    <br />
    <br />
    <a href="#screenshots--themes">View Screenshots</a>
    &middot;
    <a href="https://github.com/Kildahl/NightPost/issues/new?labels=bug">Report Bug</a>
    &middot;
    <a href="https://github.com/Kildahl/NightPost/issues/new?labels=enhancement">Request Feature</a>
  </p>
</div>



<!-- TABLE OF CONTENTS -->
<details>
  <summary>Table of Contents</summary>
  <ol>
    <li>
      <a href="#about-the-project">About The Project</a>
      <ul>
        <li><a href="#built-with">Built With</a></li>
      </ul>
    </li>
    <li>
      <a href="#getting-started">Getting Started</a>
      <ul>
        <li><a href="#prerequisites">Prerequisites</a></li>
        <li><a href="#installation">Installation</a></li>
      </ul>
    </li>
    <li>
      <a href="#usage">Usage</a>
      <ul>
        <li><a href="#keyboard-shortcuts">Keyboard Shortcuts</a></li>
        <li><a href="#configuration--themes">Configuration &amp; Themes</a></li>
        <li><a href="#screenshots--themes">Screenshots &amp; Themes</a></li>
      </ul>
    </li>
    <li><a href="#roadmap">Roadmap</a></li>
    <li><a href="#contributing">Contributing</a></li>
    <li><a href="#license">License</a></li>
    <li><a href="#contact">Contact</a></li>
    <li><a href="#acknowledgments">Acknowledgments</a></li>
  </ol>
</details>



<!-- ABOUT THE PROJECT -->
## About The Project

[![NightPost Demo][product-screenshot]](docs/assets/nightpost-demo.gif)

**NightPost** (`nightpost` / `np`) is a fast, zero-bloat terminal mail client built for Linux servers and workstations. It reads local **Maildir++** virtual domain trees and **mbox** spools directly from disk, groups conversations with full RFC 5322 threading, and renders an atomic, flicker-free 24-bit TrueColor interface.

Key highlights:
* **24-bit TrueColor TUI**: High-contrast cyber-noir themes (`bladerunner2049`, `lapd-baseline`, `lasvegas-amber`) switchable live with `t`.
* **Full Conversation Threading**: Groups messages via `Message-ID`, `In-Reply-To`, and `References` with visual reply trees (`└─ `).
* **Dual Maildir++ & mbox Engine**: Native virtual domain mailboxes (`new/`, `cur/`, `tmp/`, `.Sent`, `.Trash`, custom folders) alongside `/var/mail/mail`, `~/mbox`, `~/.nightpost/trash.mbox`, and `~/.nightpost/folders/*.mbox`.
* **Multi-Account Auto-Discovery**: Discovers accounts from `/var/mail/vhosts`, `/etc/aliases`, `$MAIL`, `/var/mail`, `/var/spool/mail`, and `~/Maildir`.
* **Fast Numeric Jump-to-ID**: Type any sequential ID (`0`–`9`) to jump straight to a message.
* **Rich Reader & Integrated Composer**: HTML-to-plaintext conversion, attachment export (`s`), replying (`r`), and local delivery via `sendmail`.
* **Wide Unicode & Emoji Alignment**: Accurate display-width calculation so emojis (`✅`, `🍺`) and East Asian characters never break table columns.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



### Built With

* [![.NET 10][DotNet]][DotNet-url]
* [![C#][CSharp]][CSharp-url]
* [![Linux][Linux]][Linux-url]
* [![MimeKit][MimeKit]][MimeKit-url]

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- GETTING STARTED -->
## Getting Started

To build and install **NightPost** locally on Linux, follow the steps below.

### Prerequisites

* Linux (`x86_64` or `arm64`)
* [.NET 10.0 SDK](https://dotnet.microsoft.com/download) (or .NET 10.0 Runtime for pre-published binaries)
* A local MTA providing `/usr/sbin/sendmail` (optional, required only for sending mail)

### Installation

1. Clone the repository
   ```sh
   git clone https://github.com/Kildahl/NightPost.git
   cd NightPost
   ```
2. Build and run the unit tests
   ```sh
   dotnet build NightPost.sln -c Release
   dotnet test NightPost.sln -c Release
   ```
3. Publish binaries to `/opt/nightpost`
   ```sh
   sudo dotnet publish src/NightPost/NightPost.csproj -c Release -o /opt/nightpost
   ```
4. Install the bundled themes and default configuration
   ```sh
   sudo mkdir -p /etc/nightpost/themes
   sudo cp themes/*.json /etc/nightpost/themes/
   sudo cp config.json /etc/nightpost/config.json
   ```
5. Create system-wide symlinks for `nightpost` and the 2-letter alias `np`
   ```sh
   sudo ln -sf /opt/nightpost/nightpost /usr/local/bin/nightpost
   sudo ln -sf /opt/nightpost/nightpost /usr/local/bin/np
   ```

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- USAGE EXAMPLES -->
## Usage

```sh
# Launch interactive TUI (auto-detects account or opens picker)
nightpost

# Or use the fast 2-letter alias
np

# Open a specific account directly
np joi@wallace.com

# List discovered accounts and threaded inbox preview without opening the TUI
np --list
```

### Keyboard Shortcuts

#### Inbox View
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

#### Message Reader View
| Key | Action |
| :--- | :--- |
| `↑` / `↓` | Scroll message body |
| `r` | Reply to current message |
| `m` | Move message to folder |
| `s` | Save attachments to a directory |
| `d` / `Delete` | Delete current message |
| `Esc` / `Backspace` | Return to Inbox |
| `q` | Quit NightPost |

### Configuration & Themes

NightPost checks `~/.config/nightpost/config.json` first, then `/etc/nightpost/config.json`:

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

Bundled themes in `/etc/nightpost/themes/` (or `~/.config/nightpost/themes/`):
* `bladerunner2049.json` — Default dark cyber-noir
* `lapd-baseline.json` — Cool cyan / navy terminal
* `lasvegas-amber.json` — Warm monochromatic amber terminal

### Screenshots & Themes

| Blade Runner 2049 (Default) | LAPD K-Baseline Cyan |
| :---: | :---: |
| ![Blade Runner 2049 Inbox](docs/assets/inbox-bladerunner2049.png) | ![LAPD K-Baseline Cyan](docs/assets/theme-lapd-baseline.png) |

| Las Vegas 2049 Amber | Message Reader |
| :---: | :---: |
| ![Las Vegas 2049 Amber](docs/assets/theme-lasvegas-amber.png) | ![Message Reader](docs/assets/reader-view.png) |

<details>
<summary>View Integrated Composer Screenshot</summary>

![Compose New Mail](docs/assets/compose-view.png)

</details>

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- ROADMAP -->
## Roadmap

- [x] 24-bit TrueColor TUI with live theme switching
- [x] Full RFC 5322 conversation threading (`Message-ID` / `In-Reply-To` / `References`)
- [x] Dual Maildir++ and mbox storage engine
- [x] Multi-account auto-discovery and dynamic `vmail` UID/GID detection
- [x] Integrated composer, reply quoting, HTML-to-text, and attachment export
- [ ] Interactive search / filter across subjects and senders
- [ ] Optional IMAP / SMTP client support for remote-only mailboxes
- [ ] PGP / GPG message verification and signing

See the [open issues](https://github.com/Kildahl/NightPost/issues) for a full list of proposed features (and known issues).

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- CONTRIBUTING -->
## Contributing

Contributions are what make the open source community such an amazing place to learn, inspire, and create. Any contributions you make are **greatly appreciated**.

If you have a suggestion that would make this better, please fork the repo and create a pull request. You can also simply open an issue with the tag `enhancement`.
Don't forget to give the project a star! Thanks again!

1. Fork the Project
2. Create your Feature Branch (`git checkout -b feature/AmazingFeature`)
3. Commit your Changes (`git commit -m 'Add some AmazingFeature'`)
4. Push to the Branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- LICENSE -->
## License

Distributed under the MIT License. See [`LICENSE`](LICENSE) for more information.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- CONTACT -->
## Contact

Jacob Kildahl Lauritsen — [@Kildahl](https://github.com/Kildahl)

Project Link: [https://github.com/Kildahl/NightPost](https://github.com/Kildahl/NightPost)

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- ACKNOWLEDGMENTS -->
## Acknowledgments

* [MimeKit](https://github.com/jstedfast/MimeKit) — Robust MIME parsing and RFC 5322 message handling
* [Charmbracelet VHS](https://github.com/charmbracelet/vhs) — Terminal GIF and screenshot recording
* [Best-README-Template](https://github.com/othneildrew/Best-README-Template) — README structure

<p align="right">(<a href="#readme-top">back to top</a>)</p>



<!-- MARKDOWN LINKS & IMAGES -->
[contributors-shield]: https://img.shields.io/github/contributors/Kildahl/NightPost.svg?style=for-the-badge
[contributors-url]: https://github.com/Kildahl/NightPost/graphs/contributors
[forks-shield]: https://img.shields.io/github/forks/Kildahl/NightPost.svg?style=for-the-badge
[forks-url]: https://github.com/Kildahl/NightPost/network/members
[stars-shield]: https://img.shields.io/github/stars/Kildahl/NightPost.svg?style=for-the-badge
[stars-url]: https://github.com/Kildahl/NightPost/stargazers
[issues-shield]: https://img.shields.io/github/issues/Kildahl/NightPost.svg?style=for-the-badge
[issues-url]: https://github.com/Kildahl/NightPost/issues
[license-shield]: https://img.shields.io/github/license/Kildahl/NightPost.svg?style=for-the-badge
[license-url]: https://github.com/Kildahl/NightPost/blob/main/LICENSE
[ci-shield]: https://img.shields.io/github/actions/workflow/status/Kildahl/NightPost/ci.yml?branch=main&style=for-the-badge&label=CI
[ci-url]: https://github.com/Kildahl/NightPost/actions/workflows/ci.yml
[product-screenshot]: docs/assets/nightpost-demo.gif
[DotNet]: https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white
[DotNet-url]: https://dotnet.microsoft.com/
[CSharp]: https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=sharp&logoColor=white
[CSharp-url]: https://learn.microsoft.com/en-us/dotnet/csharp/
[Linux]: https://img.shields.io/badge/Linux-FCC624?style=for-the-badge&logo=linux&logoColor=black
[Linux-url]: https://www.kernel.org/
[MimeKit]: https://img.shields.io/badge/MimeKit-00BCD4?style=for-the-badge
[MimeKit-url]: https://github.com/jstedfast/MimeKit
