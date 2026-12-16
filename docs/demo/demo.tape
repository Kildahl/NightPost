Output "/tmp/nightpost-demo/out/nightpost-demo.mp4"

Set Shell "bash"
Set FontFamily "JetBrains Mono"
Set FontSize 16
Set Width 1280
Set Height 720
Set Padding 14
Set Framerate 12
Set TypingSpeed 45ms
Set Theme "Catppuccin Mocha"

Hide
Type "/tmp/nightpost-demo/bin/nightpost"
Enter
Sleep 2.0s
Show

Screenshot "/tmp/nightpost-demo/out/inbox-bladerunner2049.png"

Sleep 2.0s
Down
Sleep 400ms
Down
Sleep 2.0s
Enter
Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/reader-view.png"
Sleep 1.0s

Escape
Sleep 3.0s

# Folder menu
Type "f"
Sleep 3.0s
Escape
Sleep 2.0s

# Account switcher -> k@lapd.gov -> Tab back
Type "a"
Sleep 1.0s
Down
Sleep 1.0s
Enter
Sleep 3.0s
Type "a"
Sleep 1.0s
Up
Sleep 1.0s
Enter
Sleep 1.0s

# Compose & Send
Type "n"
Sleep 700ms
Type "k@lapd.gov"
Sleep 300ms
Tab
Sleep 200ms
Tab
Sleep 200ms
Type "Dinner is ready"
Sleep 300ms
Tab
Sleep 200ms
Type "See you on the spinner pad."
Sleep 500ms
Screenshot "/tmp/nightpost-demo/out/compose-view.png"
Sleep 500ms
Ctrl+S
Sleep 2s

# Theme switching: Daylight Paper
Type "t"
Sleep 800ms
Down
Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/theme-daylight-paper.png"
Sleep 1.0s

# Theme switching: lapd-baseline
Down
Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/theme-lapd-baseline.png"
Sleep 1.0s

# Theme switching: lasvegas-amber
Down
Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/theme-lasvegas-amber.png"
Sleep 1.0s

# Theme switching: Matrix Phosphor
Down
Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/theme-matrix-phosphor.png"
Sleep 1.0s

# Theme switching: Norton Commander
Down
Sleep 1.5s
Screenshot "/tmp/nightpost-demo/out/theme-norton-commander.png"
Sleep 1.5s

Type "q"
Sleep 3.0s
Type "q"
Sleep 300ms
