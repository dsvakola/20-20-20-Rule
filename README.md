# Vidyasagar EyeCare (20-20-20 Rule Utility)

A simple, lightweight Windows 10/11 utility built for **Vidyasagar Academy** computer labs.

Every **20 minutes** of active screen use, it shows a calm 30-second corner heads-up (without stealing focus while students type), then locks all connected monitors for **1 full minute** with a clear message asking students to look far away from the screen (20+ feet), and restores everything automatically when time is up.

## Key Features
- **Zero extra software needed:** tiny native Windows `.exe` using the .NET Framework built into Windows 10/11.
- **Full-screen multi-monitor lock:** covers every connected monitor with a calm, low-glare dark screen and live countdown.
- **Blocks common bypass keys during the break:** `Alt+Tab`, `Alt+Esc`, `Alt+F4`, `Alt+Space`, `Win` keys, `Ctrl+Esc`, `Ctrl+Shift+Esc`, `Esc`, and `F11`.
- **Works for every login (Admin and standard):** runs via a Windows Scheduled Task (`BUILTIN\Users`, `HighestAvailable`) with zero UAC prompts, no 72-hour stop limit, and laptop battery restrictions turned off.
- **Idle and sleep aware:** pauses the timer when a PC sits idle (3 min) and resets to 20 min after a long rest (5 min), sleep, or `Win+L` lock (a short lock during a break resumes the remaining break seconds).
- **Instructor controls:** press **`Ctrl+Alt+Shift+E`** (or double-click the eye icon in the system tray) and enter the **PIN** to unlock early, pause for exams/demos (30/60/120 min or until resumed), trigger a test break, change settings, or exit for the session.

## What's Inside the Release Folder (`dist\VidyasagarEyeCare\`)
- `VsaEyeCare.exe` — the utility itself
- `Install.bat` / `install.ps1` — one-click installer (self-elevates to Administrator)
- `Uninstall.bat` / `uninstall.ps1` — clean uninstaller
- `config.example.ini` — reference settings file
- `README.md` — this guide

## Holiday Testing Checklist (Before Monday)
1. Build (or copy) the `dist\VidyasagarEyeCare\` folder to a USB drive.
2. **Quick test without waiting 20 minutes** (optional, before installing):
   - Open Command Prompt in the USB folder and run:
     ```bat
     VsaEyeCare.exe --test
     ```
   - On first run with no `config.ini`, enter a test PIN (4+ characters) and click **Save & Start**.
   - In test mode: **15s quiet → 10s warning toast → 15s locked break → automatic restore**.
   - While coding/typing in Notepad during the 10s warning, confirm the warning does **not** interrupt typing.
   - During the 15s break, check `Alt+Tab`, `Win`, and `Alt+F4` are blocked, and that **`Ctrl+Alt+Shift+E`** + your PIN unlocks cleanly.
   - Exit via **Instructor Controls → Exit Utility** (and delete the temporary `config.ini` in the USB folder if you want a clean slate before installing).
3. **Full install test on one lab PC:**
   - Double-click **`Install.bat`**, accept the Administrator prompt, and set your real Academy Instructor PIN.
   - Confirm the eye icon appears in the system tray (bottom-right).
   - Double-click the eye icon → enter PIN → click **Trigger Break Now** to confirm the real 60-second lock screen looks crisp on that monitor (and any second monitor).
   - Restart / log out and log back in as both a student (standard) account and an Admin account to confirm it auto-starts cleanly with no UAC prompt.

## Monday Rollout Across All Labs
1. After installing and testing **one** PC, copy:
   ```text
   C:\ProgramData\VidyasagarEyeCare\config.ini
   ```
   into your USB folder right next to `Install.bat`. *(The file stores only a salted PBKDF2 hash of your PIN—never the plaintext PIN.)*
2. Walk to each lab PC and double-click **`Install.bat`**.
3. When it says **`Found config.ini next to Install.bat. Use it for this PC? [Y/n]`**, press **Enter**.
4. Done! Every PC gets the exact same timings, message, hotkey, and hashed instructor PIN.

*(If you ever want to uninstall from a PC, double-click **`Uninstall.bat`**.)*

## Honest Windows Notes
- **`Ctrl+Alt+Del`:** Windows reserves `Ctrl+Alt+Del` for OS security, so normal software cannot block it (and trying to disable Task Manager globally is avoided so IT admins are never locked out).
- **Windows SmartScreen:** Because `VsaEyeCare.exe` is unsigned and built locally for the academy, Windows SmartScreen may show a one-time "More info → Run anyway" prompt if copied over the internet. `Install.bat` automatically runs `Unblock-File` to clear USB download flags.
- **Rebuilding from source:** On any Windows 10/11 PC, run:
  ```powershell
  powershell -ExecutionPolicy Bypass -File build.ps1
  ```
  No Visual Studio, Python, or NuGet packages required—it compiles directly with Windows' built-in `.NET Framework` C# compiler (`csc.exe`).
- **Logs:** Troubleshooting logs (never containing PINs) are stored at `%LocalAppData%\VidyasagarEyeCare\eyecare.log`.

## License
MIT License — see [LICENSE](LICENSE).
