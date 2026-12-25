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
        private readonly AppConfig _config;
        private readonly bool _testMode;
        private readonly EyeCareController _controller;
        private readonly Control _uiInvoker;
        private readonly NotifyIcon _trayIcon;
        private readonly ToolStripMenuItem _statusMenuItem;
        private readonly ToolStripMenuItem _pauseMenuItem;
        private readonly Icon _activeIcon;
        private readonly Icon _pausedIcon;
        private readonly WarningToast _toast;
        private readonly Timer _tickTimer;
        private readonly Timer _topMostTimer;
        private readonly Stopwatch _stopwatch;
        private readonly List<OverlayForm> _overlays;
        private readonly KeyboardHook _hook;

        private IntPtr _savedForegroundHwnd;
        private bool _disposed;
        private int _lastTooltipSec = -1;
        private EyeCareState _lastTooltipState;

        public TrayAppContext(AppConfig config, bool testMode)
        {
            _config = config;
            _testMode = testMode;
            _controller = new EyeCareController(config, testMode, DateTime.UtcNow);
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

            ToolStripMenuItem breakNowItem = new ToolStripMenuItem("Take Break Now");
            breakNowItem.Click += delegate
            {
                Logger.Write("INFO", "Break triggered from tray menu.");
                ApplyTransition(_controller.TriggerBreakNow(DateTime.UtcNow));
            };

            _pauseMenuItem = new ToolStripMenuItem("Pause 1 Hour");
            _pauseMenuItem.Click += delegate
            {
                if (_controller.State == EyeCareState.PausedByInstructor)
                {
                    Logger.Write("INFO", "Resumed from tray menu.");
                    ApplyTransition(_controller.Resume(DateTime.UtcNow));
                }
                else
                {
                    Logger.Write("INFO", "Paused 1 hour from tray menu.");
                    ApplyTransition(_controller.Pause(TimeSpan.FromHours(1), DateTime.UtcNow));
                }
            };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += delegate
            {
                Logger.Write("INFO", "Exited from tray menu.");
                ExitThread();
            };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(_statusMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(breakNowItem);
            menu.Items.Add(_pauseMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _activeIcon;
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;

            _toast = new WarningToast();

            _hook = new KeyboardHook(_config.GetHotkeyChord(), delegate
            {
                if (!_disposed && _uiInvoker.IsHandleCreated)
                {
                    _uiInvoker.BeginInvoke(new MethodInvoker(UnlockBreakEarly));
                }
            });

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
                "Started (mode={0}, config={1}, work={2}m, break={3}s, warn={4}s)",
                testMode ? "TEST" : "NORMAL",
                string.IsNullOrEmpty(config.SourcePath) ? "defaults" : config.SourcePath,
                config.WorkMinutes,
                config.BreakSeconds,
                config.WarningSeconds));
        }

        private void UnlockBreakEarly()
        {
            if (_disposed || _controller.State != EyeCareState.LockedBreak)
            {
                return;
            }
            Logger.Write("INFO", "Break ended early via hotkey.");
            ApplyTransition(_controller.UnlockBreakEarly(DateTime.UtcNow));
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
                else if (_toast.Visible)
                {
                    _toast.Hide();
                }

                if (res.CurrentState == EyeCareState.LockedBreak)
                {
                    EnterLockedBreak();
                }

                bool showPaused = (res.CurrentState == EyeCareState.PausedByInstructor || res.CurrentState == EyeCareState.IdlePaused);
                _trayIcon.Icon = showPaused ? _pausedIcon : _activeIcon;
                _pauseMenuItem.Text = (res.CurrentState == EyeCareState.PausedByInstructor) ? "Resume Breaks" : "Pause 1 Hour";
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
                    : "Paused";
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
            _hook.Uninstall();
            CloseOverlays();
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
            if (_disposed || _controller.State != EyeCareState.LockedBreak)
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

        public void ForceEmergencyCleanup()
        {
            _hook.Uninstall();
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

                ExitLockedBreak();
                _hook.Dispose();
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
    }
}
