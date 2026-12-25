# Vidyasagar EyeCare Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a lightweight, zero-dependency Windows 10/11 eye-care utility (`VsaEyeCare.exe`) for Vidyasagar Academy labs that enforces a 1-minute full-screen hard lock every 20 minutes for all user logins (Admin and standard), packaged in a single USB-ready folder (`dist/VidyasagarEyeCare/`).

**Architecture:** Pure C# 5 Windows Forms executable compiled with Windows' built-in .NET Framework 4.x `csc.exe` (no external packages, no runtime installs). Core logic (INI config, PBKDF2 PIN hashing/cooldown, hotkey parsing, timer/idle/session state machine, keyboard blocking rules) lives in pure non-UI classes verified by a standalone C# test runner; thin WinForms classes provide the dark slate-teal multi-monitor overlay, non-activating warning toast, tray icon, PIN/controls dialogs, and `WH_KEYBOARD_LL` hook. PowerShell/Batch scripts handle elevation, NTFS read-only ACLs, and a `BUILTIN\Users` `HighestAvailable` logon Scheduled Task.

**Tech Stack:** C# 5 (.NET Framework 4.x `csc.exe`), Windows Forms, System.Drawing, System.Security.Cryptography, Win32 P/Invoke (`user32.dll`, `kernel32.dll`), PowerShell 5.1, Windows Task Scheduler XML.

**Spec:** `docs/superpowers/specs/2026-12-25-vidyasagar-eyecare-design.md`

## Global Constraints
- Strictly C# 5 syntax (compatible with `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`: no string interpolation, `?.`, `out var`, expression-bodied members, or `nameof`).
- Zero third-party DLLs, zero network calls, zero telemetry, zero hard-coded bypass PIN.
- Exact defaults: `org_name=Vidyasagar Academy`, `break_title=Time to Rest Your Eyes`, `break_message=Look at something far away (20+ feet) and blink slowly.`, `work_minutes=20`, `warning_seconds=30`, `break_seconds=60`, `idle_pause_seconds=180`, `idle_reset_seconds=300`, `play_sound=false`, `hotkey=Ctrl+Alt+Shift+E`, `pin_iterations=100000`.
- `app.manifest` declares `asInvoker` and DPI awareness (`PerMonitorV2` with `true/PM` fallback).
- Scheduled Task `\VidyasagarEyeCare`: `BUILTIN\Users` (`S-1-5-32-545`), `InteractiveToken`, `<RunLevel>HighestAvailable</RunLevel>`, `MultipleInstancesPolicy=Parallel`, `ExecutionTimeLimit=PT0S`, `DisallowStartIfOnBatteries=false`, `StopIfGoingOnBatteries=false`.
- Single-instance mutex: `Local\VidyasagarEyeCare_Mutex`.
- Rotating log: `%LocalAppData%\VidyasagarEyeCare\eyecare.log` (256 KB max, `.old` backup, never logs PINs).
- Preserve MIT `LICENSE` from `https://github.com/dsvakola/20-20-20-Rule`; replace placeholder `README.md`.
- Keep implementation simple, clean, and easy to read.

## Review Focus
1. `config.ini` edge inputs: UTF-8 BOM, CRLF/LF, blank lines, `#`/`;` comments, spaces around `=`, out-of-range numbers, and `idle_reset_seconds < idle_pause_seconds` — parser trims/clamps safely without throwing.
2. `SessionLock` / `Suspend` interrupting `LockedBreak`: away `< break_seconds` resumes remaining break seconds; away `>= break_seconds` resets to full `work_minutes` — never resets to 20 min on a 2-second lock/unlock and never gets stuck at 0.
3. Keyboard blocking matrix: blocks `LWin`/`RWin`, `Alt+Tab`, `Alt+Shift+Tab`, `Alt+Esc`, `Alt+F4`, `Alt+Space`, `Ctrl+Esc`, `Ctrl+Shift+Esc`, `Esc`, `F11` when locked; allows typing/Backspace/Delete/Arrows/Enter/Escape when PIN dialog is open while still blocking OS escape chords; never blocks `Ctrl+Alt+Del`.
4. `PinService` fail-closed & cooldown: invalid/missing PIN fields in an existing config return `HasValidPin == false` (lock keeps enforcing, PIN controls disabled); 5 consecutive wrong guesses trigger a 30-second cooldown; valid PIN clears failures.
5. `LockedBreak` failsafe cap: `Tick` exits `LockedBreak` if wall-clock UTC time exceeds deadline by 5 seconds even if monotonic ticks stalled.

---

### Task 1: Connect Git Repository and Baseline Files
**Files:**
- Modify: `.gitignore` (create)
- Preserve: `LICENSE` (from `origin/main`)

- [ ] **Step 1:** Run `git init -b main`, add remote `https://github.com/dsvakola/20-20-20-Rule.git`, fetch `origin`, and check out `LICENSE` (and record `origin/main` as base without deleting our `docs/`).
- [ ] **Step 2:** Create `.gitignore` ignoring `dist/`, `tests/*.exe`, `*.log`, `*.old`, local `config.ini`, `*.user`, `*.pdb`.
- [ ] **Step 3:** Commit `.gitignore` and docs check (`git status` clean except untracked docs if desired, or commit `docs/` cleanly).

### Task 2: Core Non-UI Modules + Standalone Unit Tests
**Files:**
- Create: `src/Config.cs`
- Create: `src/StateMachine.cs`
- Create: `src/KeyBlocker.cs`
- Create: `tests/TestRunner.cs`

**Interfaces:**
- Produces in `VidyasagarEyeCare`:
  - `AppConfig` (`OrgName`, `BreakTitle`, `BreakMessage`, `WorkMinutes`, `WarningSeconds`, `BreakSeconds`, `IdlePauseSeconds`, `IdleResetSeconds`, `PlaySound`, `HotkeyText`, `PinSaltBase64`, `PinHashBase64`, `PinIterations`, `HasValidPin`, `SourcePath`, `Warnings`, `static LoadFromIni(string text, string sourcePath)`, `static LoadDefault()`, `string ToIniString()`, `static ResolveConfigPath(string exeDir)`)
  - `HotkeyChord` (`Ctrl`, `Alt`, `Shift`, `Key` as `System.Windows.Forms.Keys`, `RawText`, `static TryParse(string text, out HotkeyChord chord)`, `static DefaultChord()`, `bool Matches(bool ctrl, bool alt, bool shift, int vkCode)`)
  - `PinService` (`static SetNewPin(AppConfig cfg, string pin)`, `static bool VerifyPin(AppConfig cfg, string pin)`, `PinGuard` with `MaxAttempts = 5`, `CooldownSeconds = 30`, `TryResult Verify(AppConfig cfg, string pin, DateTime utcNow)`, `int GetCooldownRemainingSeconds(DateTime utcNow)`)
  - `Logger` (`static Write(string level, string message)`, `static LogPath`, rotating at 262144 bytes to `.old`)
  - `EyeCareState` (`Working`, `Warning`, `LockedBreak`, `PausedByInstructor`, `IdlePaused`, `SystemAway`)
  - `TickResult` (`StateChanged`, `PreviousState`, `CurrentState`, `RemainingSeconds`, `PlayBreakStartSound`, `PlayBreakEndSound`, `RestorePreviousWindow`, `CaptureForegroundWindow`)
  - `EyeCareController` (`EyeCareController(AppConfig config, bool testMode, DateTime utcNow)`, `TickResult Tick(double elapsedSeconds, double idleSeconds, DateTime utcNow)`, `void OnSystemAway(DateTime utcNow)`, `TickResult OnSystemResume(DateTime utcNow)`, `void TriggerBreakNow(DateTime utcNow)`, `void UnlockBreakEarly(DateTime utcNow)`, `void Pause(TimeSpan? duration, DateTime utcNow)`, `void Resume(DateTime utcNow)`, `void UpdateConfig(AppConfig config, DateTime utcNow)`, `EyeCareState State`, `double RemainingSeconds`, `double TotalBreakSeconds`, `double? PauseRemainingSeconds`)
  - `KeyBlocker` (`static bool ShouldSuppress(int vkCode, bool altDown, bool ctrlDown, bool shiftDown, bool pinDialogOpen)`) and `KeyboardHook` (IDisposable `WH_KEYBOARD_LL` wrapper with pinned delegate, instructor chord callback dispatched cleanly).

- [ ] **Step 1:** Write `tests/TestRunner.cs` covering all 5 Review Focus items plus full state machine cycle, `warning_seconds=0`, `--test` mode timings, idle pause/reset, timed pause expiry, INI round-trip, PBKDF2 hash/verify, wrong-PIN cooldown, hotkey parsing, and key blocking matrix.
- [ ] **Step 2:** Write `src/Config.cs`, `src/StateMachine.cs`, and `src/KeyBlocker.cs` (pure static decision helper + Win32 hook wrapper).
- [ ] **Step 3:** Compile `tests/TestRunner.exe` with `csc.exe` (referencing only `System.dll` and `System.Windows.Forms.dll` for `Keys`) and run it; confirm `0 failed` and all assertions pass.

### Task 3: Win32 Interop, Manifest, Icon, UI Overlays & Dialogs
**Files:**
- Create: `src/app.manifest`
- Create: `src/NativeMethods.cs`
- Create: `src/IconGenerator.cs`
- Create: `src/OverlayForm.cs`
- Create: `src/WarningToast.cs`
- Create: `src/InstructorDialogs.cs`
- Create: `src/TrayAppContext.cs`
- Create: `src/Program.cs`

**Details:**
- `OverlayForm`: borderless dark slate-teal (`#0E1D22`, card `#162C33`, text `#E8F3F1`, muted `#96B7B3`, ring `#5EC4B6`), double-buffered anti-aliased circular progress ring, primary & secondary layouts, `WS_EX_TOPMOST | WS_EX_TOOLWINDOW`, blocks `FormClosing` unless authorized or `CloseReason.WindowsShutDown`.
- `WarningToast`: rounded dark pill bottom-right of `PrimaryScreen.WorkingArea`, `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST`, `ShowWithoutActivation => true`.
- `InstructorDialogs`:
  - `FirstRunPinForm`: only shown when *no* `config.ini` exists anywhere; lets admin set & confirm PIN and saves `<exe-dir>\config.ini`.
  - `PinPromptForm`: masked PIN entry, cooldown countdown label, `Escape` closes back to locked screen; stays topmost above overlays when opened during break.
  - `InstructorControlForm`: `Unlock Break Now` (during break), `Pause` (30m / 60m / 120m / Until Resume), `Resume`, `Trigger Break Now`, `Settings`, `Exit Utility`.
  - `SettingsForm`: edit timings, warning, idle thresholds, sound, message, and optional PIN change; checks writeability of `config.ini` and shows a clear read-only message if standard user cannot write `%ProgramData%`.
- `TrayAppContext`: tray icon (`IconGenerator`), live tooltip, `Instructor Controls...` menu (PIN required), 250 ms UI timer + 200 ms topmost enforcement timer during break, `RegisterHotKey` outside break, `KeyboardHook` during break, `SystemEvents.SessionSwitch` / `PowerModeChanged` / `DisplaySettingsChanged`, foreground window save/restore, optional `SystemSounds.Asterisk` chime, clean `Dispose` guaranteeing unhook.
- `Program`: `Local\VidyasagarEyeCare_Mutex`, `--test` flag support, config resolution & fail-closed warning if existing config has invalid PIN, top-level exception handlers calling hook teardown.

- [ ] **Step 1:** Write `src/app.manifest`, `src/NativeMethods.cs`, and `src/IconGenerator.cs`.
- [ ] **Step 2:** Write `src/OverlayForm.cs` and `src/WarningToast.cs`.
- [ ] **Step 3:** Write `src/InstructorDialogs.cs`, `src/TrayAppContext.cs`, and `src/Program.cs`.

### Task 4: Build Script, Rollout Scripts, Template & Documentation
**Files:**
- Create: `build.ps1`
- Create: `config.example.ini`
- Create: `scripts/Install.bat`
- Create: `scripts/install.ps1`
- Create: `scripts/Uninstall.bat`
- Create: `scripts/uninstall.ps1`
- Modify: `README.md`

**Details:**
- `build.ps1`: compiles `src\*.cs` with `/target:winexe /win32manifest:src\app.manifest /warnaserror- /optimize+` into `dist\VidyasagarEyeCare\VsaEyeCare.exe` (zero compiler warnings expected), copies `scripts\*`, `config.example.ini`, and `README.md` into `dist\VidyasagarEyeCare\`.
- `install.ps1`: self-elevate check, `Unblock-File`, stop running `VsaEyeCare.exe`, copy exe to `C:\Program Files\VidyasagarEyeCare\`, support `-ConfigFile <path>` (cloning tested `config.ini` across all labs) or `-Pin` / interactive PIN prompt using identical PBKDF2-SHA1 (16-byte random salt, 100,000 iterations, 32-byte key), apply NTFS ACLs (`SYSTEM`/`Administrators` FullControl, `Users` ReadAndExecute), create `\VidyasagarEyeCare` Scheduled Task from XML (`S-1-5-32-545`, `InteractiveToken`, `HighestAvailable`, `Parallel`, `PT0S`, battery flags false), optional `-NoStart`, print summary table + cloning instruction.
- `uninstall.ps1`: self-elevate check, stop `VsaEyeCare.exe`, delete `\VidyasagarEyeCare` Scheduled Task, remove `C:\Program Files\VidyasagarEyeCare\`, remove `C:\ProgramData\VidyasagarEyeCare\` unless `-KeepConfig`.
- `Install.bat` / `Uninstall.bat`: double-click UAC-elevating launchers invoking PowerShell with `-ExecutionPolicy Bypass`.
- `README.md`: plain, clear guide for Vidyasagar Academy covering what it does, honest `Ctrl+Alt+Del` & SmartScreen notes, Holiday Testing Checklist, Monday All-Labs Rollout Guide (including cloning one `config.ini`), and Uninstall instructions.

- [ ] **Step 1:** Create `build.ps1`, `config.example.ini`, `scripts/Install.bat`, `scripts/install.ps1`, `scripts/Uninstall.bat`, `scripts/uninstall.ps1`, and update `README.md`.

### Task 5: Full Build, Automated Tests, Script Syntax & Runtime Verification
- [ ] **Step 1:** Run `powershell -ExecutionPolicy Bypass -File build.ps1`; confirm zero errors, zero warnings, and `dist\VidyasagarEyeCare\` contains all expected files.
- [ ] **Step 2:** Compile and run `tests\TestRunner.exe` (including verifying a `config.ini` PBKDF2 hash generated by the exact PowerShell snippet in `install.ps1` verifies cleanly in C# `PinService.VerifyPin`!).
- [ ] **Step 3:** Syntax-check `scripts\install.ps1` and `scripts\uninstall.ps1` with `[System.Management.Automation.Language.Parser]::ParseFile` and validate the Scheduled Task XML schema parses cleanly with `[xml]`.
- [ ] **Step 4:** Perform a quick non-destructive launch smoke check on `VsaEyeCare.exe` (verify exe metadata, manifest, startup/clean exit without locking the user out of the current session!) and inspect `dist\VidyasagarEyeCare\` contents.
- [ ] **Step 5:** Commit everything cleanly to `main` (tracking `origin/main` from `https://github.com/dsvakola/20-20-20-Rule.git`) and report ready-to-test instructions clearly to the user (noting whether to push to GitHub).
