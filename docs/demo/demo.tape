Output "/tmp/nightpost-demo/out/nightpost-demo.gif"

Set Shell "bash"
Set FontFamily "JetBrains Mono"
Set FontSize 24
Set Width 1920
Set Height 1080
Set Padding 20
Set Framerate 24
Set TypingSpeed 45ms
Set Theme "Catppuccin Mocha"

Hide
Type "/tmp/nightpost-demo/bin/nightpost"
Enter
Sleep 2.0s
Show

Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/inbox-bladerunner2049.png"

Down
Sleep 400ms
Down
Sleep 400ms
Enter
Sleep 1.2s
Screenshot "/tmp/nightpost-demo/out/reader-view.png"

Escape
Sleep 700ms

# Folder menu
Type "f"
Sleep 1.1s
Escape
Sleep 600ms

# Account switcher -> k@lapd.gov -> Tab back
Type "a"
Sleep 1.0s
Down
Sleep 500ms
Enter
Sleep 1.2s
Tab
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
Sleep 700ms
Screenshot "/tmp/nightpost-demo/out/compose-view.png"
Ctrl+S
Sleep 1.2s

# Theme switching: lapd-baseline
Type "t"
Sleep 800ms
Down
Sleep 400ms
Enter
Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/theme-lapd-baseline.png"

# Theme switching: lasvegas-amber
Type "t"
Sleep 800ms
Down
Sleep 400ms
Enter
Sleep 1.0s
Screenshot "/tmp/nightpost-demo/out/theme-lasvegas-amber.png"

Type "q"
Sleep 300ms
