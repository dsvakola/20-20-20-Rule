using System;
using System.IO;
using System.Windows.Forms;
using VidyasagarEyeCare;

internal static class TestRunner
{
    private static int _passed;
    private static int _failed;

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--verify-ini")
        {
            AppConfig cfg = AppConfig.LoadFromFile(args[1]);
            bool ok = cfg.HasValidPin && PinService.VerifyPin(cfg, "2468");
            Console.WriteLine(ok ? "INI PIN VERIFY: OK" : "INI PIN VERIFY: FAIL");
            return ok ? 0 : 1;
        }

        Run("Config defaults", TestConfigDefaults);
        Run("Config INI edge inputs and clamping", TestConfigEdgeInputs);
        Run("Config INI round-trip", TestConfigRoundTrip);
        Run("Hotkey parsing", TestHotkeyParsing);
        Run("PIN hash, verify, and invalid config fail-closed", TestPinHashing);
        Run("PIN guard cooldown after 5 failures", TestPinCooldown);
        Run("State machine full cycle", TestStateMachineFullCycle);
        Run("State machine warning_seconds = 0", TestStateMachineNoWarning);
        Run("State machine test mode timings", TestStateMachineTestMode);
        Run("State machine idle pause and reset", TestStateMachineIdlePauseAndReset);
        Run("State machine instructor pause expiry", TestStateMachinePauseExpiry);
        Run("State machine session away during break (< break_seconds)", TestAwayDuringBreakShort);
        Run("State machine session away during break (>= break_seconds)", TestAwayDuringBreakLong);
        Run("State machine session away during work (< break_seconds)", TestAwayDuringWorkShort);
        Run("State machine break failsafe wall-clock cap", TestBreakFailsafeCap);
        Run("KeyBlocker decision matrix", TestKeyBlockerMatrix);

        Console.WriteLine();
        Console.WriteLine(string.Format("Results: {0} passed, {1} failed", _passed, _failed));
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine("[PASS] " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
        }
    }

    private static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static void AssertEq<T>(T expected, T actual, string msg)
    {
        if (!object.Equals(expected, actual))
        {
            throw new Exception(string.Format("{0}: expected '{1}', got '{2}'", msg, expected, actual));
        }
    }

    private static void TestConfigDefaults()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        AssertEq("Vidyasagar Academy", cfg.OrgName, "OrgName");
        AssertEq(20, cfg.WorkMinutes, "WorkMinutes");
        AssertEq(30, cfg.WarningSeconds, "WarningSeconds");
        AssertEq(60, cfg.BreakSeconds, "BreakSeconds");
        AssertEq(180, cfg.IdlePauseSeconds, "IdlePauseSeconds");
        AssertEq(300, cfg.IdleResetSeconds, "IdleResetSeconds");
        AssertEq(false, cfg.PlaySound, "PlaySound");
        AssertEq("Ctrl+Alt+Shift+E", cfg.HotkeyText, "HotkeyText");
        AssertEq(100000, cfg.PinIterations, "PinIterations");
        Assert(!cfg.HasValidPin, "Default config should not have a bypass PIN");
    }

    private static void TestConfigEdgeInputs()
    {
        string ini = "\uFEFF# header comment\r\n" +
                     "; semicolon comment\n" +
                     "  [General]  \r\n" +
                     "  work_minutes = 0 \r\n" +
                     "break_seconds = -5\n" +
                     "warning_seconds = 999\r\n" +
                     "idle_pause_seconds = 240\n" +
                     "idle_reset_seconds = 60\n" +
                     "play_sound = YES\n" +
                     "hotkey = bad-hotkey\n" +
                     "unknown_key = ignored\n";

        AppConfig cfg = AppConfig.LoadFromIni(ini, "mem.ini");
        AssertEq(1, cfg.WorkMinutes, "WorkMinutes clamped min");
        AssertEq(10, cfg.BreakSeconds, "BreakSeconds clamped min");
        AssertEq(300, cfg.WarningSeconds, "WarningSeconds clamped max");
        AssertEq(240, cfg.IdlePauseSeconds, "IdlePauseSeconds");
        AssertEq(240, cfg.IdleResetSeconds, "IdleResetSeconds raised to match pause");
        AssertEq(true, cfg.PlaySound, "PlaySound yes");
        AssertEq("Ctrl+Alt+Shift+E", cfg.HotkeyText, "Invalid hotkey fallback");
        Assert(cfg.Warnings.Count >= 4, "Should record warnings for clamped/invalid values");
    }

    private static void TestConfigRoundTrip()
    {
        AppConfig original = AppConfig.LoadDefault();
        original.OrgName = "Vidyasagar Academy Lab 2";
        original.WorkMinutes = 25;
        original.BreakSeconds = 45;
        original.PlaySound = true;
        PinService.SetNewPin(original, "4321");

        string serialized = original.ToIniString();
        AppConfig loaded = AppConfig.LoadFromIni(serialized, "roundtrip.ini");
        AssertEq("Vidyasagar Academy Lab 2", loaded.OrgName, "OrgName");
        AssertEq(25, loaded.WorkMinutes, "WorkMinutes");
        AssertEq(45, loaded.BreakSeconds, "BreakSeconds");
        AssertEq(true, loaded.PlaySound, "PlaySound");
        Assert(loaded.HasValidPin, "HasValidPin");
        Assert(PinService.VerifyPin(loaded, "4321"), "PIN matches after round-trip");
        Assert(!PinService.VerifyPin(loaded, "4320"), "Wrong PIN rejected");
    }

    private static void TestHotkeyParsing()
    {
        HotkeyChord chord;
        Assert(HotkeyChord.TryParse("Ctrl+Alt+Shift+E", out chord), "Valid default chord");
        Assert(chord.Matches(true, true, true, (int)Keys.E), "Matches exact chord");
        Assert(!chord.Matches(true, false, true, (int)Keys.E), "Rejects missing Alt");

        HotkeyChord bad;
        Assert(!HotkeyChord.TryParse("E", out bad), "Requires modifier");
        Assert(!HotkeyChord.TryParse("Ctrl+Alt", out bad), "Requires non-modifier key");
        Assert(!HotkeyChord.TryParse("Ctrl+LWin", out bad), "Rejects Win key as target");
    }

    private static void TestPinHashing()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        PinService.SetNewPin(cfg, "1984");
        Assert(cfg.HasValidPin, "HasValidPin after SetNewPin");
        Assert(PinService.VerifyPin(cfg, "1984"), "Valid PIN");
        Assert(!PinService.VerifyPin(cfg, "0000"), "Invalid PIN");

        AppConfig corrupt = AppConfig.LoadFromIni("pin_salt=notbase64\npin_hash=abc\n", "bad.ini");
        Assert(!corrupt.HasValidPin, "Corrupt PIN fails closed");
        Assert(!PinService.VerifyPin(corrupt, "1984"), "Corrupt PIN rejects verification");
    }

    private static void TestPinCooldown()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        PinService.SetNewPin(cfg, "7777");
        PinGuard guard = new PinGuard();
        DateTime t0 = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);

        for (int i = 0; i < 4; i++)
        {
            AssertEq(PinAttemptResult.InvalidPin, guard.Verify(cfg, "1111", t0.AddSeconds(i)), "Attempt " + (i + 1));
        }
        AssertEq(PinAttemptResult.LockedOut, guard.Verify(cfg, "1111", t0.AddSeconds(4)), "5th triggers lockout");
        AssertEq(PinAttemptResult.LockedOut, guard.Verify(cfg, "7777", t0.AddSeconds(10)), "Even correct PIN blocked during cooldown");
        Assert(guard.GetCooldownRemainingSeconds(t0.AddSeconds(10)) == 24, "Cooldown remaining seconds");
        AssertEq(PinAttemptResult.Success, guard.Verify(cfg, "7777", t0.AddSeconds(34)), "Works once cooldown expires");
        AssertEq(0, guard.FailedAttempts, "Failures cleared on success");
    }

    private static void TestStateMachineFullCycle()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        cfg.PlaySound = true;
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        AssertEq(EyeCareState.Working, c.State, "Initial");

        TickResult r1 = c.Tick(1169, 0, t = t.AddSeconds(1169));
        Assert(!r1.StateChanged && c.State == EyeCareState.Working, "Still working at 31s left");

        TickResult r2 = c.Tick(2, 0, t = t.AddSeconds(2));
        Assert(r2.StateChanged && r2.CurrentState == EyeCareState.Warning, "Enters Warning at 29s left");

        TickResult r3 = c.Tick(29, 0, t = t.AddSeconds(29));
        Assert(r3.StateChanged && r3.CurrentState == EyeCareState.LockedBreak, "Enters LockedBreak at 0s");
        Assert(r3.CaptureForegroundWindow && r3.PlayBreakStartSound, "Flags capture + start sound");

        TickResult r4 = c.Tick(59, 59, t = t.AddSeconds(59));
        Assert(!r4.StateChanged && c.State == EyeCareState.LockedBreak, "Does NOT idle-pause during break");

        TickResult r5 = c.Tick(1, 60, t = t.AddSeconds(1));
        Assert(r5.StateChanged && r5.CurrentState == EyeCareState.Working, "Restores to Working at 60s");
        Assert(r5.RestorePreviousWindow && r5.PlayBreakEndSound, "Flags restore + end sound");
        Assert(Math.Abs(c.RemainingSeconds - 1200) < 0.01, "Resets to full 20 min");
    }

    private static void TestStateMachineNoWarning()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        cfg.WorkMinutes = 1;
        cfg.WarningSeconds = 0;
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        TickResult r = c.Tick(60, 0, t.AddSeconds(60));
        Assert(r.StateChanged && r.CurrentState == EyeCareState.LockedBreak, "Skips warning directly to break");
    }

    private static void TestStateMachineTestMode()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, true, t);

        TickResult r1 = c.Tick(15, 200, t = t.AddSeconds(15));
        Assert(r1.CurrentState == EyeCareState.Warning, "Test mode enters Warning at 15s (ignores idle)");
        TickResult r2 = c.Tick(10, 210, t = t.AddSeconds(10));
        Assert(r2.CurrentState == EyeCareState.LockedBreak, "Test mode enters LockedBreak at 25s");
        TickResult r3 = c.Tick(15, 225, t = t.AddSeconds(15));
        Assert(r3.CurrentState == EyeCareState.Working, "Test mode restores after 15s break");
    }

    private static void TestStateMachineIdlePauseAndReset()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        c.Tick(600, 0, t = t.AddSeconds(600));
        TickResult rPause = c.Tick(1, 180, t = t.AddSeconds(1));
        AssertEq(EyeCareState.IdlePaused, rPause.CurrentState, "Enters IdlePaused at 180s idle");

        // Short idle (200s < 300s reset) resumes frozen remaining time (~600s).
        TickResult rBackShort = c.Tick(1, 0, t = t.AddSeconds(1));
        AssertEq(EyeCareState.Working, rBackShort.CurrentState, "Resumes Working");
        Assert(Math.Abs(c.RemainingSeconds - 600) < 1.5, "Preserved frozen work time");

        // Long idle (>= 300s) resets to full 1200s.
        c.Tick(1, 180, t = t.AddSeconds(1));
        c.Tick(120, 300, t = t.AddSeconds(120));
        TickResult rBackLong = c.Tick(1, 0, t = t.AddSeconds(1));
        AssertEq(EyeCareState.Working, rBackLong.CurrentState, "Resumes Working after long idle");
        Assert(Math.Abs(c.RemainingSeconds - 1200) < 0.1, "Reset to full 20 min");
    }

    private static void TestStateMachinePauseExpiry()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        TickResult paused = c.Pause(TimeSpan.FromMinutes(30), t);
        AssertEq(EyeCareState.PausedByInstructor, paused.CurrentState, "Paused");
        Assert(c.PauseRemainingSeconds(t.AddMinutes(10)).Value > 1190, "Pause remaining tracks time");

        TickResult stillPaused = c.Tick(1, 0, t.AddMinutes(29));
        AssertEq(EyeCareState.PausedByInstructor, stillPaused.CurrentState, "Still paused at 29m");

        TickResult resumed = c.Tick(1, 0, t.AddMinutes(30));
        Assert(resumed.StateChanged && resumed.CurrentState == EyeCareState.Working, "Auto-resumes at 30m");
    }

    private static void TestAwayDuringBreakShort()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        c.TriggerBreakNow(t);
        c.Tick(40, 0, t = t.AddSeconds(40)); // 20s left in break
        c.OnSystemAway(t);
        AssertEq(EyeCareState.SystemAway, c.State, "Away");

        TickResult res = c.OnSystemResume(t.AddSeconds(5));
        AssertEq(EyeCareState.LockedBreak, res.CurrentState, "Resumes LockedBreak after short away");
        Assert(Math.Abs(c.RemainingSeconds - 20) < 0.1, "Resumes remaining 20s instead of resetting");
    }

    private static void TestAwayDuringBreakLong()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        c.TriggerBreakNow(t);
        c.OnSystemAway(t);
        TickResult res = c.OnSystemResume(t.AddSeconds(60));
        AssertEq(EyeCareState.Working, res.CurrentState, "Resets to Working after full break away");
        Assert(res.RestorePreviousWindow, "Flags restore previous window");
        Assert(Math.Abs(c.RemainingSeconds - 1200) < 0.1, "Full 20 min");
    }

    private static void TestAwayDuringWorkShort()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        c.Tick(500, 0, t = t.AddSeconds(500)); // 700s left
        c.OnSystemAway(t);
        TickResult res = c.OnSystemResume(t.AddSeconds(20));
        AssertEq(EyeCareState.Working, res.CurrentState, "Returns to Working");
        Assert(Math.Abs(c.RemainingSeconds - 700) < 0.1, "Preserves remaining 700s");
    }

    private static void TestBreakFailsafeCap()
    {
        AppConfig cfg = AppConfig.LoadDefault();
        cfg.BreakSeconds = 60;
        DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
        EyeCareController c = new EyeCareController(cfg, false, t);

        c.TriggerBreakNow(t);
        // Simulate stalled monotonic timer where elapsedSeconds is 0 but wall clock jumped +66s.
        TickResult r = c.Tick(0, 0, t.AddSeconds(66));
        Assert(r.StateChanged && r.CurrentState == EyeCareState.Working, "Failsafe exits break after break_seconds + 5");
    }

    private static void TestKeyBlockerMatrix()
    {
        // Locked (PIN dialog closed)
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_LWIN, false, false, false, false), "LWin blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_RWIN, false, false, false, false), "RWin blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_TAB, true, false, false, false), "Alt+Tab blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_TAB, true, false, true, false), "Alt+Shift+Tab blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_ESCAPE, true, false, false, false), "Alt+Esc blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_F4, true, false, false, false), "Alt+F4 blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_SPACE, true, false, false, false), "Alt+Space blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_ESCAPE, false, true, false, false), "Ctrl+Esc blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_ESCAPE, false, true, true, false), "Ctrl+Shift+Esc blocked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_ESCAPE, false, false, false, false), "Esc blocked when locked");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_F11, false, false, false, false), "F11 blocked when locked");

        // PIN dialog open
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_LWIN, false, false, false, true), "LWin still blocked during PIN");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_TAB, true, false, false, true), "Alt+Tab still blocked during PIN");
        Assert(KeyBlocker.ShouldSuppress(KeyBlocker.VK_F4, true, false, false, true), "Alt+F4 still blocked during PIN");
        Assert(!KeyBlocker.ShouldSuppress(KeyBlocker.VK_ESCAPE, false, false, false, true), "Esc allowed to cancel PIN");
        Assert(!KeyBlocker.ShouldSuppress((int)Keys.D5, false, false, false, true), "Digits allowed in PIN");
        Assert(!KeyBlocker.ShouldSuppress((int)Keys.Back, false, false, false, true), "Backspace allowed in PIN");
        Assert(!KeyBlocker.ShouldSuppress((int)Keys.Enter, false, false, false, true), "Enter allowed in PIN");

        // Ctrl+Alt+Del never suppressed
        Assert(!KeyBlocker.ShouldSuppress(KeyBlocker.VK_DELETE, true, true, false, false), "Ctrl+Alt+Del untouched");
    }
}
