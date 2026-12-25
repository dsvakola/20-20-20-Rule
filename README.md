# Vidyasagar EyeCare (20-20-20 Rule Utility)

A simple, install-and-forget Windows 10/11 utility for **Vidyasagar Academy** computer labs.

Every **20 minutes** of active screen use, it shows a gentle 30-second corner warning (without interrupting typing), then locks all connected monitors for **1 full minute** reminding students to look far away (20+ feet), and restores their screen automatically when the minute ends.

**No PIN, no setup wizard, no extra software required.**

## How to Install on Every Lab PC
1. Copy the **`dist\VidyasagarEyeCare\`** folder to a USB drive.
2. On each student PC, double-click **`Install.bat`** and click **Yes** on the Administrator prompt.
3. Done! It installs to `C:\Program Files\VidyasagarEyeCare\`, starts immediately, and auto-starts for **every user** (Admin and standard accounts) on every login.

*(To remove it from a PC later, double-click **`Uninstall.bat`**.)*

## What It Does
- **20 min work → 30s corner warning → 60s dark full-screen lock → automatic restore.**
- **Covers every connected monitor** and blocks `Alt+Tab`, `Alt+Esc`, `Alt+F4`, `Alt+Space`, `Win` keys, `Ctrl+Esc`, `Ctrl+Shift+Esc`, `Esc`, and `F11` during the 1-minute break. (`Ctrl+Alt+Del` stays untouched as required by Windows.)
- **Idle and sleep aware:** pauses the timer after 3 minutes of no keyboard/mouse activity, resets to 20 minutes after 5 minutes idle or sleep/lock ≥ 1 minute, and resumes remaining break seconds if locked briefly mid-break.
- **Simple tray icon menu** (bottom-right eye icon): view countdown, **Take Break Now** (handy for testing), **Pause 1 Hour** / **Resume Breaks**, or **Exit**.
- **Quick early unlock during a break:** press **`Ctrl+Alt+Shift+E`**.

## Quick Test (Without Waiting 20 Minutes)
- Double-click **`VsaEyeCare.exe`** directly, right-click the eye icon in the system tray, and click **Take Break Now** (60-second lock, press `Ctrl+Alt+Shift+E` anytime to end early).
- Or run `VsaEyeCare.exe --test` from Command Prompt for a fast cycle (**15s quiet → 10s warning → 15s lock → auto restore**).

## Optional Customization
You don't need any config file. If you ever want different timings or message text, copy `config.example.ini` to `config.ini` next to `Install.bat` (or next to `VsaEyeCare.exe`), edit it, and run `Install.bat`.

## Rebuilding from Source
Double-click **`Build.bat`** (or run `powershell -ExecutionPolicy Bypass -File build.ps1`). No Visual Studio or extra packages needed—uses Windows' built-in `.NET Framework` C# compiler (`csc.exe`).

## Logs & Notes
- Troubleshooting logs are saved to `%LocalAppData%\VidyasagarEyeCare\eyecare.log`.
- Windows SmartScreen may show a one-time notice for unsigned local apps; `Install.bat` automatically clears USB download flags with `Unblock-File`.

## License
MIT License — see [LICENSE](LICENSE).
