using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Media;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VidyasagarEyeCare
{
    internal sealed class TrayAppContext : ApplicationContext
    {
        private const int HotkeyId = 0x5641;

        private AppConfig _config;
        private readonly bool _testMode;
        private readonly EyeCareController _controller;
        private readonly PinGuard _pinGuard;
        private readonly Control _uiInvoker;
        private readonly HotkeyWindow _hotkeyWindow;
        private readonly NotifyIcon _trayIcon;
        private readonly ToolStripMenuItem _statusMenuItem;
        private readonly Icon _activeIcon;
        private readonly Icon _pausedIcon;
        private readonly WarningToast _toast;
        private readonly Timer _tickTimer;
        private readonly Timer _topMostTimer;
        private readonly Stopwatch _stopwatch;
        private readonly List<OverlayForm> _overlays;

        private KeyboardHook _hook;
        private IntPtr _savedForegroundHwnd;
        private bool _dialogOpen;
        private bool _disposed;
        private bool _hotkeyRegistered;
        private int _lastTooltipSec = -1;
        private EyeCareState _lastTooltipState;

        public TrayAppContext(AppConfig config, bool testMode)
        {
            _config = config;
            _testMode = testMode;
            _controller = new EyeCareController(config, testMode, DateTime.UtcNow);
            _pinGuard = new PinGuard();
            _overlays = new List<OverlayForm>();

            _uiInvoker = new Control();
            IntPtr dummy = _uiInvoker.Handle;
            if (dummy == IntPtr.Zero)
            {
                throw new InvalidOperationException("Unable to create UI invoker handle.");
            }

            _activeIcon = IconGenerator.CreateTrayIcon(false);
            _pausedIcon = IconGenerator.CreateTrayIcon(true);

            _statusMenuItem = new ToolStripMenuItem("Starting...");
            _statusMenuItem.Enabled = false;

            ToolStripMenuItem controlsItem = new ToolStripMenuItem("Instructor Controls...");
            controlsItem.Click += delegate { RequestInstructorDialog(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(_statusMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(controlsItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _activeIcon;
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { RequestInstructorDialog(); };

            _toast = new WarningToast();

            _hotkeyWindow = new HotkeyWindow(delegate { RequestInstructorDialog(); });
            RebuildHook();
            RegisterGlobalHotkey();

            _stopwatch = Stopwatch.StartNew();

            _tickTimer = new Timer();
            _tickTimer.Interval = 250;
            _tickTimer.Tick += OnTick;
            _tickTimer.Start();

            _topMostTimer = new Timer();
            _topMostTimer.Interval = 200;
            _topMostTimer.Tick += OnEnforceTopMost;

            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            UpdateTrayStatus();
            Logger.Write("INFO", string.Format(
                "Started (mode={0}, config={1}, work={2}m, break={3}s, warn={4}s, pinValid={5})",
                testMode ? "TEST" : "NORMAL",
                string.IsNullOrEmpty(config.SourcePath) ? "defaults" : config.SourcePath,
                config.WorkMinutes,
                config.BreakSeconds,
                config.WarningSeconds,
                config.HasValidPin));
        }

        private void RebuildHook()
        {
            if (_hook != null)
            {
                _hook.Uninstall();
                _hook.Dispose();
                _hook = null;
            }
            _hook = new KeyboardHook(_config.GetHotkeyChord(), delegate
            {
                if (!_disposed && _uiInvoker.IsHandleCreated)
                {
                    _uiInvoker.BeginInvoke(new MethodInvoker(RequestInstructorDialog));
                }
            });
        }

        private void RegisterGlobalHotkey()
        {
            UnregisterGlobalHotkey();
            HotkeyChord chord = _config.GetHotkeyChord();
            _hotkeyRegistered = NativeMethods.RegisterHotKey(
                _hotkeyWindow.Handle,
                HotkeyId,
                chord.GetWin32Modifiers(),
                (uint)chord.Key);
            if (!_hotkeyRegistered)
            {
                Logger.Write("WARN", "Could not register global hotkey: " + chord.RawText);
            }
        }

        private void UnregisterGlobalHotkey()
        {
            if (_hotkeyRegistered && _hotkeyWindow != null)
            {
                NativeMethods.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyId);
                _hotkeyRegistered = false;
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_disposed) return;

            double elapsed = _stopwatch.Elapsed.TotalSeconds;
            _stopwatch.Restart();

            double idleSeconds = NativeMethods.GetIdleSeconds();
            TickResult res = _controller.Tick(elapsed, idleSeconds, DateTime.UtcNow);
            ApplyTransition(res);
            UpdateLiveUi();
        }

        private void ApplyTransition(TickResult res)
        {
            if (res.CaptureForegroundWindow)
            {
                _savedForegroundHwnd = NativeMethods.GetForegroundWindow();
            }

            if (res.StateChanged)
            {
                Logger.Write("INFO", string.Format("State: {0} -> {1}", res.PreviousState, res.CurrentState));

                if (res.PreviousState == EyeCareState.LockedBreak && res.CurrentState != EyeCareState.LockedBreak)
                {
                    ExitLockedBreak();
                }

                if (res.CurrentState == EyeCareState.Warning)
                {
                    _toast.ShowOrUpdate((int)Math.Ceiling(res.RemainingSeconds), _config.OrgName, _testMode);
                }
                else
                {
                    if (_toast.Visible) _toast.Hide();
                }

                if (res.CurrentState == EyeCareState.LockedBreak)
                {
                    EnterLockedBreak();
                }

                if (res.CurrentState == EyeCareState.PausedByInstructor || res.CurrentState == EyeCareState.IdlePaused)
                {
                    _trayIcon.Icon = _pausedIcon;
                }
                else
                {
                    _trayIcon.Icon = _activeIcon;
                }
            }

            if (res.PlayBreakStartSound || res.PlayBreakEndSound)
            {
                try { SystemSounds.Asterisk.Play(); } catch { }
            }

            if (res.RestorePreviousWindow && _savedForegroundHwnd != IntPtr.Zero)
            {
                try
                {
                    if (NativeMethods.IsWindow(_savedForegroundHwnd))
                    {
                        NativeMethods.SetForegroundWindow(_savedForegroundHwnd);
                    }
                }
                catch { }
                _savedForegroundHwnd = IntPtr.Zero;
            }
        }

        private void UpdateLiveUi()
        {
            if (_controller.State == EyeCareState.Warning)
            {
                _toast.ShowOrUpdate((int)Math.Ceiling(_controller.RemainingSeconds), _config.OrgName, _testMode);
            }
            else if (_controller.State == EyeCareState.LockedBreak)
            {
                for (int i = 0; i < _overlays.Count; i++)
                {
                    _overlays[i].UpdateProgress(_controller.RemainingSeconds, _controller.TotalBreakSeconds, _config, _testMode);
                }
            }
            UpdateTrayStatus();
        }

        private void UpdateTrayStatus()
        {
            EyeCareState state = _controller.State;
            int sec;
            string text;

            if (state == EyeCareState.PausedByInstructor)
            {
                double? rem = _controller.PauseRemainingSeconds(DateTime.UtcNow);
                sec = rem.HasValue ? (int)Math.Ceiling(rem.Value) : -1;
                text = rem.HasValue
                    ? string.Format("Paused ({0} left)", FormatTime(sec))
                    : "Paused until resumed";
            }
            else if (state == EyeCareState.IdlePaused)
            {
                sec = (int)Math.Ceiling(_controller.RemainingSeconds);
                text = "Idle — timer paused";
            }
            else if (state == EyeCareState.SystemAway)
            {
                sec = 0;
                text = "Screen away / locked";
            }
            else if (state == EyeCareState.LockedBreak)
            {
                sec = (int)Math.Ceiling(_controller.RemainingSeconds);
                text = string.Format("Eye break active ({0})", FormatTime(sec));
            }
            else
            {
                sec = (int)Math.Ceiling(_controller.RemainingSeconds);
                text = string.Format("Next break in {0}", FormatTime(sec));
            }

            if (state == _lastTooltipState && sec == _lastTooltipSec)
            {
                return;
            }
            _lastTooltipState = state;
            _lastTooltipSec = sec;

            if (_testMode) text += " [TEST]";
            if (!_config.HasValidPin) text += " [PIN INVALID]";

            _statusMenuItem.Text = text;
            string tooltip = "Vidyasagar EyeCare — " + text;
            if (tooltip.Length > 63) tooltip = tooltip.Substring(0, 63);
            _trayIcon.Text = tooltip;
        }

        private static string FormatTime(int totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            int m = totalSeconds / 60;
            int s = totalSeconds % 60;
            if (m > 0) return string.Format("{0}m {1:00}s", m, s);
            return string.Format("{0}s", s);
        }

        private void EnterLockedBreak()
        {
            UnregisterGlobalHotkey();
            _hook.PinDialogOpen = _dialogOpen;
            if (!_hook.Install())
            {
                Logger.Write("WARN", "Failed to install WH_KEYBOARD_LL hook.");
            }
            BuildOverlays();
            _topMostTimer.Start();
        }

        private void ExitLockedBreak()
        {
            _topMostTimer.Stop();
            if (_hook != null)
            {
                _hook.PinDialogOpen = false;
                _hook.Uninstall();
            }
            CloseOverlays();
            if (!_disposed)
            {
                RegisterGlobalHotkey();
            }
        }

        private void BuildOverlays()
        {
            CloseOverlays();
            Screen[] screens = Screen.AllScreens;
            Screen primary = Screen.PrimaryScreen;

            for (int i = 0; i < screens.Length; i++)
            {
                bool isPrimary = (primary != null && screens[i].DeviceName == primary.DeviceName) || (i == 0 && primary == null);
                OverlayForm form = new OverlayForm(
                    screens[i],
                    isPrimary,
                    _config,
                    _testMode,
                    _controller.RemainingSeconds,
                    _controller.TotalBreakSeconds);
                _overlays.Add(form);
                form.Show();
            }
        }

        private void CloseOverlays()
        {
            for (int i = 0; i < _overlays.Count; i++)
            {
                OverlayForm form = _overlays[i];
                try
                {
                    form.AllowClose = true;
                    form.Close();
                    form.Dispose();
                }
                catch { }
            }
            _overlays.Clear();
        }

        private void OnEnforceTopMost(object sender, EventArgs e)
        {
            if (_disposed || _dialogOpen || _controller.State != EyeCareState.LockedBreak)
            {
                return;
            }
            for (int i = 0; i < _overlays.Count; i++)
            {
                _overlays[i].EnforceTopMost();
            }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (_disposed) return;
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect || e.Reason == SessionSwitchReason.RemoteDisconnect)
            {
                Logger.Write("INFO", "Session away: " + e.Reason);
                ApplyTransition(_controller.OnSystemAway(DateTime.UtcNow));
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect || e.Reason == SessionSwitchReason.RemoteConnect)
            {
                Logger.Write("INFO", "Session resume: " + e.Reason);
                _stopwatch.Restart();
                ApplyTransition(_controller.OnSystemResume(DateTime.UtcNow));
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (_disposed) return;
            if (e.Mode == PowerModes.Suspend)
            {
                Logger.Write("INFO", "Power suspend.");
                ApplyTransition(_controller.OnSystemAway(DateTime.UtcNow));
            }
            else if (e.Mode == PowerModes.Resume)
            {
                Logger.Write("INFO", "Power resume.");
                _stopwatch.Restart();
                ApplyTransition(_controller.OnSystemResume(DateTime.UtcNow));
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_disposed) return;
            if (_toast != null && _toast.Visible)
            {
                _toast.PositionBottomRight();
            }
            if (_controller.State == EyeCareState.LockedBreak)
            {
                Logger.Write("INFO", "Display settings changed during break; rebuilding overlays.");
                BuildOverlays();
            }
        }

        private void RequestInstructorDialog()
        {
            if (_disposed || _dialogOpen) return;

            _dialogOpen = true;
            bool duringBreak = (_controller.State == EyeCareState.LockedBreak);
            if (_hook != null) _hook.PinDialogOpen = true;

            try
            {
                using (PinPromptForm pinForm = new PinPromptForm(_config, _pinGuard, duringBreak))
                {
                    if (pinForm.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }
                }

                // Authenticated instructor controls
                using (InstructorControlForm ctrlForm = new InstructorControlForm(_controller.State, _statusMenuItem.Text))
                {
                    if (ctrlForm.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    HandleInstructorAction(ctrlForm.SelectedAction);
                }
            }
            finally
            {
                _dialogOpen = false;
                if (_hook != null) _hook.PinDialogOpen = false;
                if (_controller.State == EyeCareState.LockedBreak && !_disposed)
                {
                    OnEnforceTopMost(null, EventArgs.Empty);
                }
            }
        }

        private void HandleInstructorAction(InstructorAction action)
        {
            DateTime now = DateTime.UtcNow;
            switch (action)
            {
                case InstructorAction.UnlockNow:
                    Logger.Write("INFO", "Instructor unlocked break early.");
                    ApplyTransition(_controller.UnlockBreakEarly(now));
                    break;
                case InstructorAction.Pause30:
                    Logger.Write("INFO", "Instructor paused for 30 minutes.");
                    ApplyTransition(_controller.Pause(TimeSpan.FromMinutes(30), now));
                    break;
                case InstructorAction.Pause60:
                    Logger.Write("INFO", "Instructor paused for 60 minutes.");
                    ApplyTransition(_controller.Pause(TimeSpan.FromMinutes(60), now));
                    break;
                case InstructorAction.Pause120:
                    Logger.Write("INFO", "Instructor paused for 120 minutes.");
                    ApplyTransition(_controller.Pause(TimeSpan.FromMinutes(120), now));
                    break;
                case InstructorAction.PauseIndefinite:
                    Logger.Write("INFO", "Instructor paused until resumed.");
                    ApplyTransition(_controller.Pause(null, now));
                    break;
                case InstructorAction.Resume:
                    Logger.Write("INFO", "Instructor resumed breaks.");
                    ApplyTransition(_controller.Resume(now));
                    break;
                case InstructorAction.TriggerBreakNow:
                    Logger.Write("INFO", "Instructor triggered break now.");
                    ApplyTransition(_controller.TriggerBreakNow(now));
                    break;
                case InstructorAction.OpenSettings:
                    using (SettingsForm sf = new SettingsForm(_config))
                    {
                        if (sf.ShowDialog() == DialogResult.OK && sf.UpdatedConfig != null)
                        {
                            _config = sf.UpdatedConfig;
                            _controller.UpdateConfig(_config, now);
                            RebuildHook();
                            if (_controller.State != EyeCareState.LockedBreak)
                            {
                                RegisterGlobalHotkey();
                            }
                            else
                            {
                                _hook.PinDialogOpen = true;
                                _hook.Install();
                            }
                            Logger.Write("INFO", "Instructor updated settings.");
                        }
                    }
                    break;
                case InstructorAction.ExitApp:
                    Logger.Write("INFO", "Instructor exited utility.");
                    ExitThread();
                    break;
            }
        }

        public void ForceEmergencyCleanup()
        {
            ExitLockedBreak();
        }

        protected override void Dispose(bool disposing)
        {
            if (_disposed) return;
            _disposed = true;

            if (disposing)
            {
                SystemEvents.SessionSwitch -= OnSessionSwitch;
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

                _tickTimer.Stop();
                _tickTimer.Dispose();
                _topMostTimer.Stop();
                _topMostTimer.Dispose();

                UnregisterGlobalHotkey();
                ExitLockedBreak();
                if (_hook != null)
                {
                    _hook.Dispose();
                    _hook = null;
                }
                if (_hotkeyWindow != null) _hotkeyWindow.DestroyHandle();
                if (_toast != null)
                {
                    _toast.Hide();
                    _toast.Dispose();
                }
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _activeIcon.Dispose();
                _pausedIcon.Dispose();
                _uiInvoker.Dispose();
            }

            base.Dispose(disposing);
        }

        private sealed class HotkeyWindow : NativeWindow
        {
            private readonly Action _onHotkey;

            public HotkeyWindow(Action onHotkey)
            {
                _onHotkey = onHotkey;
                CreateHandle(new CreateParams());
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == NativeMethods.WM_HOTKEY && _onHotkey != null)
                {
                    _onHotkey();
                }
                base.WndProc(ref m);
            }
        }
    }
}
