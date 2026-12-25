# Vidyasagar EyeCare — Design Document

**Date:** 2026-12-25  
**Target:** Windows 10 / 11 lab PCs across all Vidyasagar Academy labs  
**Repository:** `https://github.com/dsvakola/20-20-20-Rule` (`main` branch; preserve existing MIT `LICENSE`, replace placeholder `README.md`)  
**Artifact path:** `docs/superpowers/specs/2026-12-25-vidyasagar-eyecare-design.md`

---

## 1. Intent and Why

Students at Vidyasagar Academy spend long coding sessions looking closely at PC monitors. To protect their eyesight, every student PC will automatically enforce a break inspired by the 20-20-20 rule: **every 20 minutes of active screen use, the screen hard-locks for 1 full minute**, instructing students to look far away from the monitor (20+ feet), and automatically restores their workspace when the minute ends.

The academy is closed for holidays through Sunday, and classes resume Monday. The utility must be ready for installation and hands-on testing tomorrow so it rolls out smoothly across all labs by Monday.

---

## 2. Goals, Non-Goals, and Anti-Goals

### Goals
- **Automatic 20-minute / 1-minute eye-break cycle** on every Windows 10/11 student PC across all labs.
- **Hard lock during the 1-minute break**: opaque full-screen overlay across *all* connected monitors, topmost enforcement, blocks common bypass shortcuts (`Alt+Tab`, `Alt+Shift+Tab`, `Alt+Esc`, `Alt+F4`, `Alt+Space`, `Win` keys, `Ctrl+Esc`, `Ctrl+Shift+Esc`, `Esc`, `F11`), ignores close attempts, and restores cleanly when the countdown reaches `00:00`.
- **Pre-break warning**: small corner countdown (default 30 seconds before lock) that never steals keyboard focus, letting students hit Save and finish a thought.
- **Instructor-only controls**: students cannot pause, adjust, or exit the utility. An instructor uses a secret hotkey (`Ctrl+Alt+Shift+E`) or the tray menu plus a **salted, hashed PIN** to unlock early, pause for exams/demos (timed or until resume), trigger a test break, edit settings, or exit for the session.
- **Zero-dependency lab deployment**: a single tiny (~100 KB) native Windows `.exe` (`VsaEyeCare.exe`) compiled with Windows' built-in .NET Framework 4.x `csc.exe`, paired with `Install.bat` / `install.ps1` and `Uninstall.bat` / `uninstall.ps1` in one portable folder for USB rollout.
- **Idle and system-state awareness**: pauses/resets the 20-minute timer when nobody is using the PC, when Windows locks (`Win+L`), sleeps, or switches user sessions, so empty PCs do not lock unnecessarily and breaks never hang across wake-up.
- **Auto-start for every user (Admin or standard):** A logon Scheduled Task (`\VidyasagarEyeCare` for `BUILTIN\Users`, `HighestAvailable`, no 72-hour timeout, battery-safe) enforces breaks identically for every login with no UAC prompts.
- **Easy weekend verification**: built-in PIN-protected **Trigger Break Now** option plus a fast `--test` cycle mode (only when no live instance is running) so staff can verify every lab PC without waiting 20 minutes each.

### Non-Goals
- Central LAN / server-based teacher dashboard (each PC operates independently offline; remote control can be added as a separate future phase if needed).
- Linux or macOS support.
- Blocking `Ctrl+Alt+Del` or modifying Windows policies like `DisableTaskMgr` (Windows reserves `Ctrl+Alt+Del` for OS security; tampering with it risks antivirus blocks and IT lockouts).
- Student tracking, telemetry, analytics, or network communication of any kind.
- Aggressive watchdog daemons that respawn manually killed processes.

### Anti-Goals (Failure Modes Even If It "Works")
- Leaving any PC stuck locked after a crash, sleep/wake, monitor hotplug, or forgotten unlock flow.
- Slowing down typing, stealing focus, or intercepting coding shortcuts during the 20-minute work interval.
- Closing student editors or interrupting `Ctrl+S` during the pre-break warning.
- Shipping a hard-coded bypass password in the binary that students could discover.
- Requiring Visual Studio, Python, .NET SDK installs, or internet access on student PCs.
- Triggering widespread Windows Defender / antivirus alerts across lab PCs (as PyInstaller bundles frequently do).

---

## 3. Constraints and Environment

- **Platform:** Windows 10 and Windows 11 (64-bit, standard PCs; built for .NET Framework 4.x, preinstalled on Windows 10/11).
- **Build toolchain available on this machine:** `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5 language syntax only — no string interpolation, `?.`, `out var`, or C# 6+ features).
- **User accounts:** Student and instructor PCs may log in as **either** standard (non-admin) accounts or local Administrators, and users may run elevated ("Run as Administrator") tools. Every user gets the exact same alert and hard lock:
  - The executable manifest uses `asInvoker` so manual launches never trigger unexpected UAC prompts.
  - Installed lab PCs auto-start via a Windows Scheduled Task for `BUILTIN\Users` with `LogonType=InteractiveToken`, `<RunLevel>HighestAvailable</RunLevel>`, `MultipleInstancesPolicy=Parallel`, `ExecutionTimeLimit=PT0S` (never killed after the default 72 hours), and battery restrictions disabled.
  - In an **Admin** session, the task launches automatically with High Integrity (no UAC prompt), so the `WH_KEYBOARD_LL` hook and topmost overlay still enforce breaks over elevated windows. In a **Standard user** session, it launches at Medium Integrity (no UAC prompt) with NTFS ACLs protecting the binary and `config.ini` from edits.
  - *Honest OS boundary:* A determined local Administrator still has full OS rights to disable the task or delete files via elevated OS tools; eye-care enforcement is identical for everyone during normal use.
- **Multi-monitor & DPI:** Lab PCs may use mixed DPI scaling (100% / 125% / 150%) or dual monitors. The app must declare DPI awareness so overlays cover 100% of every monitor with no exposed edges.
- **No external runtime dependencies or third-party DLLs:** Pure .NET Framework 4.x (`System`, `System.Windows.Forms`, `System.Drawing`, `System.Security.Cryptography`) and Win32 P/Invoke (`user32.dll`, `kernel32.dll`, `dwmapi.dll` if needed).
- **Timeline:** Ready by tomorrow (Dec 26, 2026) for holiday installation and testing before Monday classes resume.

---

## 4. Approaches Considered

1. **Native Windows C# WinForms `.exe` via built-in .NET Framework `csc.exe` *(Chosen)***
   - *How it looks:* Single ~100 KB native `.exe`, zero installs on lab PCs, minimal RAM/CPU, direct Win32 `WH_KEYBOARD_LL` hook, multi-monitor topmost overlays, clean Defender compatibility, accompanied by `install.ps1`/`Install.bat` and `uninstall.ps1`/`Uninstall.bat`.
   - *Tradeoff:* Windows-only.

2. **Python (Tkinter + `ctypes`) packaged via PyInstaller *(Rejected)***
   - *Why rejected:* Bundled `.exe`s are 30–80 MB, Python 3.14 packaging compatibility is fragile, and PyInstaller bundles commonly trigger Windows Defender false positives across lab PCs. Unbundled Python requires matching installs on every PC.

3. **Native C# agent + LAN teacher dashboard *(Rejected for now)***
   - *Why rejected:* Adds firewall rules, IP/discovery config, and extra moving parts across multiple labs. Can be layered onto Approach 1 later if synchronized exam pausing across rooms becomes necessary.

*(Browser / Electron app was ruled out immediately as far too heavy and weak at locking Windows shortcuts.)*

---

## 5. System Design

### 5.1 Application Lifecycle & Single Instance
- Runs silently as a Windows Forms tray application (`VsaEyeCare.exe`, no console window, `asInvoker` manifest).
- Uses a session-scoped named mutex (`Local\VidyasagarEyeCare_Mutex`) so two copies never run in the same user session, while fast user switching / separate Windows sessions remain independent.
- Command-line flags:
  - *(none)* — normal mode using loaded config.
  - `--test` — fast verification mode (only runs if no instance is already active in this session): e.g., 15 s work → 10 s warning → 15 s break, clearly labeled `(TEST MODE)` in the tray tooltip and overlay subtitle.
- If launched with **no** existing `config.ini` anywhere (portable first-run before running `install.ps1`), shows a simple first-run setup dialog to create an instructor PIN and save `config.ini` beside the `.exe` (or exits cleanly if cancelled). Never falls back to a hard-coded bypass PIN.

### 5.2 Configuration (`config.ini`)
Plain `key=value` UTF-8 text file (zero JSON library dependency). Lookup order:
1. `%ProgramData%\VidyasagarEyeCare\config.ini` *(installed lab location; protected read-only for standard users)*
2. `<exe-dir>\config.ini` *(portable testing fallback)*

Settings and defaults:

| Key | Default | Valid Range / Notes |
|-----|---------|---------------------|
| `org_name` | `Vidyasagar Academy` | Displayed on break overlay and warning |
| `break_title` | `Time to Rest Your Eyes` | Headline on primary break overlay |
| `break_message` | `Look at something far away (20+ feet) and blink slowly.` | Guidance copy on overlay |
| `work_minutes` | `20` | 1–120 minutes |
| `warning_seconds` | `30` | 0–300 seconds (`0` disables toast) |
| `break_seconds` | `60` | 10–600 seconds |
| `idle_pause_seconds` | `180` | 0 = disabled; otherwise 30–3600 s of no input pauses work timer |
| `idle_reset_seconds` | `300` | If idle lasts this long (must be ≥ pause threshold when both > 0), resets work timer to full interval on return |
| `play_sound` | `false` | Optional subtle chime at break start/end (off by default so quiet labs aren't disturbed) |
| `hotkey` | `Ctrl+Alt+Shift+E` | Parsed modifiers + key for instructor dialog |
| `pin_salt` | *(required)* | Base64 16-byte random salt |
| `pin_hash` | *(required)* | Base64 32-byte PBKDF2 (`Rfc2898DeriveBytes`, HMAC-SHA1 for broad .NET 4.x compatibility) |
| `pin_iterations` | `100000` | PBKDF2 iteration count |

**Corrupt/missing fields** *(builder/design call)*: Validate and clamp out-of-range numeric values and log warnings to the rotating log. If an *existing* `config.ini` has missing or invalid PIN fields, **fail closed**: keep running and enforcing the 20-minute / 1-minute breaks (so eyesight protection stays active and nobody can hijack the PIN), disable PIN-protected controls, and display a clear tray/log status warning instructing an admin to run `Install.bat` to repair `%ProgramData%\VidyasagarEyeCare\config.ini`. Only prompt to create a new PIN when *no* `config.ini` exists at all (portable first-run).

### 5.3 Timer State Machine
States: `Working` → `Warning` → `LockedBreak` → `Working` (plus `PausedByInstructor`, `IdlePaused`, `SystemAway`).

- **Clock source:** Monotonic `Stopwatch` for elapsed seconds in every state, ticked by a lightweight UI `Timer` (e.g., 250 ms or 500 ms interval — negligible CPU).
- **Failsafe wall-clock cap:** During `LockedBreak`, also check `DateTime.UtcNow` against break deadline so a break can never persist beyond `break_seconds + 5` seconds even under bizarre timer stalls.
- **Idle detection:** During `Working` and `Warning`, poll Win32 `GetLastInputInfo`.
  - If idle ≥ `idle_pause_seconds`, hide any warning toast and enter `IdlePaused` (remaining work time frozen).
  - If idle reaches `idle_reset_seconds` (eyes already rested away from screen), mark reset pending so when input resumes, state returns to `Working` with a fresh full `work_minutes` countdown.
  - Note: `IdlePaused` never triggers during `LockedBreak` (students are *supposed* to stop touching the PC during a break!).
- **Session & power events** *(builder/design call resolving lock-during-break)*: Subscribe to `SystemEvents.SessionSwitch` and `SystemEvents.PowerModeChanged`:
  - `SessionLock`, `ConsoleDisconnect`, `RemoteDisconnect`, `Suspend`: record away timestamp and prior state (`Working`/`Warning` with remaining work seconds, or `LockedBreak` with remaining break seconds). If currently in `LockedBreak`, immediately release the keyboard hook and close overlays while entering `SystemAway`.
  - `SessionUnlock`, `ConsoleConnect`, `RemoteConnect`, `Resume`:
    - If away ≥ `break_seconds`, eyes have rested for the full break duration → reset to a fresh `Working` interval (`work_minutes`).
    - If away < `break_seconds` and prior state was `LockedBreak`, resume `LockedBreak` with only the **remaining break seconds** (prevents bypassing a break with a 2-second `Ctrl+Alt+Del` → Lock → Unlock, while giving credit for seconds already rested).
    - If away < `break_seconds` and prior state was `Working` or `Warning`, resume with the remaining work seconds (strictly > 0).
- **Pre-break `Warning`:** When remaining work time ≤ `warning_seconds`, show the corner warning toast (without activating or stealing focus). Update countdown every second. If `warning_seconds == 0`, jump directly from `Working` to `LockedBreak`.

### 5.4 Hard-Lock Overlay & Keyboard Hook
- **Entering `LockedBreak`:**
  1. Remember foreground window handle (`GetForegroundWindow`) so we can politely restore focus afterward (`SetForegroundWindow`, ignoring failures if closed).
  2. Hide the warning toast and close any open non-PIN menus.
  3. Install the `WH_KEYBOARD_LL` low-level keyboard hook (`SetWindowsHookEx`), pinning the callback delegate in a field so the GC can never collect it.
  4. Spawn one borderless `TopMost` overlay form per monitor in `Screen.AllScreens` (`WS_EX_TOPMOST | WS_EX_TOOLWINDOW`, excluded from taskbar and `Alt+Tab`).
  5. Start a 200 ms enforcement timer that calls `SetWindowPos(..., HWND_TOPMOST, bounds, SWP_NOACTIVATE | SWP_SHOWWINDOW)` (unless the PIN dialog is currently shown, in which case the PIN dialog stays topmost above the primary overlay).
  6. Listen to `SystemEvents.DisplaySettingsChanged` during the break to immediately add/remove/resize overlay forms if a monitor is plugged in, unplugged, or rotated.
- **Visual design of overlay** *(calm, low-glare dark palette)*:
  - Background: deep slate-teal (`#0E1D22`), subtle elevated panel (`#162C33`), soft off-white text (`#E8F3F1`), muted secondary text (`#96B7B3`), soothing teal accent ring (`#5EC4B6`).
  - **Primary monitor:** `VIDYASAGAR ACADEMY` label, headline (`Time to Rest Your Eyes`), short guidance copy, large tabular countdown (`01:00` → `00:00`) inside a smooth progress ring, and footer (`Screen restores automatically when time is up.`).
  - **Secondary monitors:** Same opaque dark backdrop with compact centered academy header, brief message, and countdown.
  - Shows **no close button, no minimize/maximize, no snooze button**.
- **Pre-break warning toast:**
  - Compact rounded pill anchored bottom-right inside `PrimaryScreen.WorkingArea` (clears taskbar), matching dark slate-teal palette with accent countdown (`Eye break in 30s — save your work`).
  - Uses `CreateParams` with `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST` and overrides `ShowWithoutActivation => true` so typing in VS Code / IDE / browser is never interrupted.
- **Keyboard blocking inside `WH_KEYBOARD_LL`:**
  - Hook callback must be fast and non-blocking (no disk I/O, no modal dialogs directly inside the hook; dispatch hotkey trigger via `BeginInvoke`).
  - First, check the configured instructor hotkey chord (e.g., `Ctrl+Alt+Shift+E` keydown). Track modifier key state safely with `GetAsyncKeyState` as well as keydown events so stuck modifiers can't break the chord. If matched, swallow the key and `BeginInvoke` the PIN dialog.
  - When **overlay is locked and PIN dialog is closed**, suppress (`return (IntPtr)1`):
    - `LWin`, `RWin` (prevents Start, `Win+D`, `Win+R`, `Win+Tab`, `Win+M`, `Win+E`, etc.)
    - `Alt+Tab`, `Alt+Shift+Tab`, `Alt+Esc`, `Alt+F4`, `Alt+Space`
    - `Ctrl+Esc` (Start Menu)
    - `Ctrl+Shift+Esc` (Task Manager shortcut)
    - `Esc`, `F11`
  - When **PIN dialog is open**, still suppress OS escape shortcuts (`LWin`, `RWin`, `Alt+Tab`, `Alt+Esc`, `Alt+F4`, `Ctrl+Esc`, `Ctrl+Shift+Esc`) while allowing digits/text characters, `Backspace`, `Delete`, `Left`/`Right`, `Enter`, and `Escape` (which cancels the PIN dialog and returns to the locked overlay).
  - **Mouse:** Opaque full-screen overlays across all monitors block clicking any underlying window without needing elevated `BlockInput`.
  - **No `Ctrl+Alt+Del` blocking** (impossible cleanly in user-mode Windows; documented honestly in README).
  - **Closing guard:** `FormClosing` sets `e.Cancel = true` during `LockedBreak` unless triggered by timer completion, instructor PIN unlock, session/power event, or `CloseReason.WindowsShutDown`. Never block Windows shutdown/logoff.
- **Exiting `LockedBreak`:**
  - Stop enforcement timer, unsubscribe `DisplaySettingsChanged`, call `UnhookWindowsHookEx` in `try/finally`, close all overlay forms (and any open PIN dialog), play optional gentle chime if enabled, attempt to restore previous foreground window, reset timer to full `work_minutes`, and enter `Working`.
  - Top-level handlers (`Application.ThreadException`, `AppDomain.CurrentDomain.UnhandledException`, and `try/finally` around `Application.Run`) guarantee hook removal on any unexpected crash or exit.

### 5.5 Instructor Hotkey, PIN Dialog & Controls
- **Trigger:**
  - Secret global hotkey (`Ctrl+Alt+Shift+E`, registered via `RegisterHotKey` during non-break states and matched inside `WH_KEYBOARD_LL` during `LockedBreak`).
  - System tray icon double-click or menu click (`Instructor Controls...`) — always requires the PIN first.
- **PIN verification:**
  - Masked text box, PBKDF2 hash check using constant-time byte comparison.
  - Lockout cooldown after repeated wrong guesses (e.g., 5 wrong attempts → 30-second cooldown before trying again) so students cannot brute-force a 4-digit PIN during a 60-second break.
  - After successful PIN entry during `LockedBreak`, shows compact choices right in place (or unlocks directly to a controls dialog):
    - **Unlock Break Now** (ends current break and restarts 20-min timer)
    - **Pause** (30 min / 60 min / 120 min / Until Resume — timed pause auto-resumes!)
    - **Resume** (when paused)
    - **Trigger Break Now** (fast test button for lab verification!)
    - **Settings** (edit timings, warning, idle thresholds, sound, message, or change PIN; requires admin permissions if `config.ini` is in `%ProgramData%` and ACL-locked, and displays a clear message pointing to `install.ps1` if read-only for the current student account!)
    - **Exit Utility** (cleanly exits current session without uninstalling)
- **System tray icon:**
  - Minimal crisp eye icon generated programmatically or embedded as `.ico`.
  - Tooltip shows live status (e.g., `Vidyasagar EyeCare — Break in 14m 22s`, `Paused (42m left)`, or `Idle paused`).
  - Menu items: live status line (disabled label), `Instructor Controls...` (PIN required). No unauthenticated Pause or Exit buttons.

### 5.6 Logging
- Small rotating plain-text log at `%LocalAppData%\VidyasagarEyeCare\eyecare.log`.
- Logs: app start/version/mode, config source & validation warnings, break start/end, idle pause/reset, session lock/unlock/sleep, instructor actions (unlock/pause/resume/test/exit — **never** logs PINs or typed input), unhandled exceptions.
- Auto-rotates when exceeding 256 KB (keeps 1 backup `.old` file).

### 5.7 Packaging, Rollout & Uninstall Scripts
Single portable release folder (`dist\VidyasagarEyeCare\`) ready to copy to a USB drive and deploy across every lab:
- `VsaEyeCare.exe` — compiled native Windows executable (with embedded `.ico` and `app.manifest` for DPI awareness + `asInvoker`).
- `Install.bat` / `install.ps1` — self-elevates UAC, unblocks files (`Unblock-File`), stops any running instance, copies `VsaEyeCare.exe` to `C:\Program Files\VidyasagarEyeCare\`, creates/updates `C:\ProgramData\VidyasagarEyeCare\config.ini`:
  - Supports `-ConfigFile <path>` so once the academy sets up and tests one lab PC, the exact same pre-configured `config.ini` (including hashed PIN!) can be copied to every other PC without re-typing settings!
  - Otherwise interactively prompts for an instructor PIN (with confirmation) and optional custom timings (defaulting cleanly to 20 min / 60 s / 30 s warning).
  - Applies NTFS ACLs on `C:\ProgramData\VidyasagarEyeCare\` and `C:\Program Files\VidyasagarEyeCare\` so `SYSTEM` and `Administrators` have Full Control and `Users` have Read/Execute only (students cannot delete the `.exe` or edit `config.ini`).
  - Registers a Windows Scheduled Task (`\VidyasagarEyeCare`, created from XML via `schtasks /Create /XML ... /F`) triggered on logon of **any user** (`BUILTIN\Users`, `InteractiveToken`, `<RunLevel>HighestAvailable</RunLevel>`, `MultipleInstancesPolicy=Parallel`, `ExecutionTimeLimit=PT0S`, `DisallowStartIfOnBatteries=false`, `StopIfGoingOnBatteries=false`) pointing to `"C:\Program Files\VidyasagarEyeCare\VsaEyeCare.exe"`. This ensures identical break enforcement for both standard accounts and Admin accounts (including over elevated windows) with zero UAC prompts.
  - Starts the utility immediately for the current session (optional `-NoStart` switch).
- `Uninstall.bat` / `uninstall.ps1` — self-elevates UAC, stops running `VsaEyeCare.exe` instances, deletes the `\VidyasagarEyeCare` Scheduled Task, removes `C:\Program Files\VidyasagarEyeCare\`, and removes `C:\ProgramData\VidyasagarEyeCare\` (unless `-KeepConfig` is passed).
- `config.example.ini` — documented template for reference.
- `README.md` — concise setup guide, honest `Ctrl+Alt+Del` & SmartScreen notes, **Holiday Testing Checklist**, and **Monday Rollout Guide** (including cloning one tested `config.ini` across all labs).

### 5.8 Verification Plan (How It Will Be Tested)
1. **Build check:** `build.ps1` compiles cleanly with zero warnings/errors using `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` on Windows 10/11.
2. **Unit/logic smoke tests:** Small automated C# test runner (compiled in `tests/` or temp output, not shipped in `dist/`) covering:
   - Timer state transitions (`Working` → `Warning` → `LockedBreak` → `Working`, `warning_seconds=0`, `IdlePaused` freeze vs `idle_reset_seconds` reset, timed instructor pause expiry, `SystemAway` reset when away ≥ `break_seconds`, resuming remaining *break* seconds when `LockedBreak` is interrupted for < `break_seconds`, resuming remaining *work* seconds when `Working`/`Warning` is interrupted for < `break_seconds`).
   - INI parsing, defaults, clamping of invalid values, round-trip save.
   - PBKDF2 PIN hash generation, verification, constant-time compare, wrong-PIN cooldown logic.
   - Hotkey chord parsing (`Ctrl+Alt+Shift+E` and invalid fallback).
   - Keyboard blocking decision matrix (pure static helper deciding block vs allow for each key + modifier + PIN-dialog-open state!).
3. **Interactive Windows smoke check on this PC** (or step-by-step manual test script for the user's holiday check on lab PCs):
   - Launch `--test` mode, confirm warning toast does NOT steal focus while typing in Notepad/IDE.
   - Confirm overlay covers screen cleanly with crisp DPI scaling, countdown ticks down smoothly, `Alt+Tab`/`Win`/`Alt+F4`/`Ctrl+Esc` are blocked, and screen restores automatically at `00:00`.
   - Confirm instructor hotkey (`Ctrl+Alt+Shift+E`) opens PIN dialog during break, wrong PIN stays locked (and triggers cooldown after 5 tries), correct PIN unlocks cleanly and allows Pause/Resume/Exit.
   - Confirm tray menu requires PIN and shows no unauthenticated Exit/Pause.
   - Confirm `Install.bat` / `Uninstall.bat` cleanly install, set ACLs, create/delete the `\VidyasagarEyeCare` Scheduled Task (`HighestAvailable`, `PT0S`, battery flags off), and remove everything (dry-run validated on scripts and full test steps documented for the user's lab PC test).

---

## 6. Left to the Builder
- Exact C# class/file split under `src/` (keep small, readable, well-factored files).
- Exact vector drawing coordinates for the custom app icon (`.ico` generator) and circular countdown progress ring (`Graphics.SmoothingMode = AntiAlias` + double-buffered panel to prevent flicker).
- Exact layout sizing/fonts (Segoe UI family, crisp scaling across 1366×768 laptops and 1920×1080+ monitors, plus high-DPI 125%/150%).
- Exact rotation filename and timestamp format for `%LocalAppData%\VidyasagarEyeCare\eyecare.log`.
- Whether `Install.bat` prints a quick summary table of the installed settings and the exact command for copying the same `config.ini` to remaining lab PCs.
