#!/usr/bin/env python3
"""Creates a synthetic Blade Runner 2049 Maildir demo environment for VHS recordings."""

import json
import os
import shutil

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BASE = "/tmp/nightpost-demo"

for sub in [
    "vhosts/wallace.com/joi/Maildir/new",
    "vhosts/wallace.com/joi/Maildir/cur",
    "vhosts/wallace.com/joi/Maildir/tmp",
    "vhosts/wallace.com/joi/Maildir/.Sent/new",
    "vhosts/wallace.com/joi/Maildir/.Sent/cur",
    "vhosts/wallace.com/joi/Maildir/.Sent/tmp",
    "vhosts/wallace.com/joi/Maildir/.Trash/new",
    "vhosts/wallace.com/joi/Maildir/.Trash/cur",
    "vhosts/wallace.com/joi/Maildir/.Trash/tmp",
    "vhosts/wallace.com/joi/Maildir/.Baseline/new",
    "vhosts/wallace.com/joi/Maildir/.Baseline/cur",
    "vhosts/wallace.com/joi/Maildir/.Baseline/tmp",
    "vhosts/lapd.gov/k/Maildir/new",
    "vhosts/lapd.gov/k/Maildir/cur",
    "vhosts/lapd.gov/k/Maildir/tmp",
    "vhosts/lapd.gov/k/Maildir/.Sent/new",
    "vhosts/lapd.gov/k/Maildir/.Sent/cur",
    "vhosts/lapd.gov/k/Maildir/.Sent/tmp",
    "vhosts/lapd.gov/k/Maildir/.Trash/new",
    "vhosts/lapd.gov/k/Maildir/.Trash/cur",
    "vhosts/lapd.gov/k/Maildir/.Trash/tmp",
    "home/.config/nightpost",
    "themes",
    "out",
]:
    os.makedirs(os.path.join(BASE, sub), exist_ok=True)

themes_src = os.path.join(REPO_ROOT, "themes")
for filename in os.listdir(themes_src):
    if filename.endswith(".json"):
        shutil.copy2(os.path.join(themes_src, filename), os.path.join(BASE, "themes", filename))

sendmail_path = os.path.join(BASE, "mock-sendmail.sh")
with open(sendmail_path, "w", encoding="utf-8") as f:
    f.write("#!/bin/sh\ncat > /dev/null\nexit 0\n")
os.chmod(sendmail_path, 0o755)

config = {
    "ActiveTheme": "bladerunner2049",
    "ThemesDirectory": os.path.join(BASE, "themes"),
    "DefaultAccount": "joi@wallace.com",
    "VhostsRootPath": os.path.join(BASE, "vhosts"),
    "RootMboxPath": os.path.join(BASE, "nonexistent-mbox"),
    "AliasesFilePath": os.path.join(BASE, "nonexistent-aliases"),
    "SendmailPath": sendmail_path,
    "VmailUid": -1,
    "VmailGid": -1,
    "DefaultAttachmentsSaveDirectory": os.path.join(BASE, "home"),
    "DisplayNames": {
        "joi@wallace.com": "Joi",
        "k@lapd.gov": "Officer K",
    },
}
with open(os.path.join(BASE, "home/.config/nightpost/config.json"), "w", encoding="utf-8") as f:
    json.dump(config, f, indent=2)

emails_joi = [
    (
        "vhosts/wallace.com/joi/Maildir/new/1794600100.M1P1.wallace",
        """From: Officer K <k@lapd.gov>
To: Joi <joi@wallace.com>
Subject: Baseline Calibration Report #KD6-3.7
Date: Fri, 13 Nov 2049 20:15:00 +0000
Message-ID: <msg-1@lapd.gov>

Joi,

Just finished the post-baseline debrief at LAPD HQ.
Within cells interlinked. Everything checked out green.

Heading back to the apartment now.
- K
""",
    ),
    (
        "vhosts/wallace.com/joi/Maildir/.Sent/cur/1794600200.M2P1.wallace:2,S",
        """From: Joi <joi@wallace.com>
To: Officer K <k@lapd.gov>
Subject: Re: Baseline Calibration Report #KD6-3.7
Date: Fri, 13 Nov 2049 20:19:00 +0000
Message-ID: <msg-2@wallace.com>
In-Reply-To: <msg-1@lapd.gov>
References: <msg-1@lapd.gov>

I'm so glad, K. I have dinner waiting on the holo-projector.
Let me know when you're on the spinner pad.

- Joi
""",
    ),
    (
        "vhosts/wallace.com/joi/Maildir/cur/1794600300.M3P1.wallace:2,S",
        """From: Officer K <k@lapd.gov>
To: Joi <joi@wallace.com>
Subject: Re: Baseline Calibration Report #KD6-3.7
Date: Fri, 13 Nov 2049 20:24:00 +0000
Message-ID: <msg-3@lapd.gov>
In-Reply-To: <msg-2@wallace.com>
References: <msg-1@lapd.gov> <msg-2@wallace.com>

Five minutes out. Bringing real rain tonight.
""",
    ),
    (
        "vhosts/wallace.com/joi/Maildir/new/1794600400.M4P1.wallace",
        """From: Wallace Corp Firmware <ota@wallace.com>
To: Joi <joi@wallace.com>
Subject: ✅ Emanator Firmware v2.049 Ready
Date: Fri, 13 Nov 2049 18:30:00 +0000
Message-ID: <ota-2049@wallace.com>

Emanator mobile projection firmware v2.049 is ready to install.
- Improved rain-particle diffraction rendering
- 24-bit TrueColor holographic projection
""",
    ),
    (
        "vhosts/wallace.com/joi/Maildir/cur/1794590000.M5P1.wallace:2,S",
        """From: Luv <luv@wallace.com>
To: Joi <joi@wallace.com>
Subject: Wallace Corp Quarterly Telemetry Digest
Date: Thu, 12 Nov 2049 14:00:00 +0000
Message-ID: <digest-01@wallace.com>

All Wallace Corp Maildir nodes operating at nominal latency.
DMARC & OpenDKIM signatures verified across sector 7G.
""",
    ),
    (
        "vhosts/wallace.com/joi/Maildir/.Baseline/cur/1794580000.M6P1.wallace:2,S",
        """From: Dr. Ana Stelline <ana@stelline-labs.com>
To: Joi <joi@wallace.com>
Subject: Memory Lattice Synthesis Notes
Date: Wed, 11 Nov 2049 09:45:00 +0000
Message-ID: <mem-01@stelline-labs.com>

A little detail makes all the difference in how a memory feels.
""",
    ),
]

for rel, content in emails_joi:
    with open(os.path.join(BASE, rel), "w", encoding="utf-8") as f:
        f.write(content)

emails_k = [
    (
        "vhosts/lapd.gov/k/Maildir/new/1794600500.M1P1.lapd",
        """From: Lt. Joshi <joshi@lapd.gov>
To: Officer K <k@lapd.gov>
Subject: Case #KD6-3.7 — Sapper Morton Farm
Date: Fri, 13 Nov 2049 19:00:00 +0000
Message-ID: <case-1@lapd.gov>

K,

Review the lab findings from Sector 4 before morning shift.
Keep this off the main precinct feed.

- Lt. Joshi
""",
    ),
    (
        "vhosts/lapd.gov/k/Maildir/cur/1794595000.M2P1.lapd:2,S",
        """From: LAPD Dispatch <dispatch@lapd.gov>
To: Officer K <k@lapd.gov>
Subject: Spinner #24 Maintenance Complete
Date: Thu, 12 Nov 2049 22:10:00 +0000
Message-ID: <disp-24@lapd.gov>

Thruster calibration and baseline transponder verified.
""",
    ),
]

for rel, content in emails_k:
    with open(os.path.join(BASE, rel), "w", encoding="utf-8") as f:
        f.write(content)

print("Demo environment created at", BASE)
