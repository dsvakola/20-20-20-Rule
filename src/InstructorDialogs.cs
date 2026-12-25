using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VidyasagarEyeCare
{
    internal enum InstructorAction
    {
        None,
        UnlockNow,
        Pause30,
        Pause60,
        Pause120,
        PauseIndefinite,
        Resume,
        TriggerBreakNow,
        OpenSettings,
        ExitApp
    }

    internal static class DialogTheme
    {
        public static readonly Font BaseFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        public static readonly Font BoldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font TitleFont = new Font("Segoe UI", 12f, FontStyle.Bold);
        public static readonly Color HeaderColor = Color.FromArgb(20, 52, 61);
        public static readonly Color AccentColor = Color.FromArgb(46, 134, 122);
    }

    internal sealed class FirstRunPinForm : Form
    {
        private readonly TextBox _pinBox;
        private readonly TextBox _confirmBox;
        private readonly NumericUpDown _workMinutesBox;
        private readonly NumericUpDown _breakSecondsBox;
        private readonly NumericUpDown _warningSecondsBox;
        private readonly Label _errorLabel;

        public AppConfig ResultConfig { get; private set; }

        public FirstRunPinForm(AppConfig baseConfig, string savePath)
        {
            Text = "Vidyasagar EyeCare — First-Time Setup";
            Font = DialogTheme.BaseFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(420, 340);
            TopMost = true;

            Label title = new Label();
            title.Text = "Set Instructor PIN (First-Time Setup)";
            title.Font = DialogTheme.TitleFont;
            title.ForeColor = DialogTheme.HeaderColor;
            title.Location = new Point(20, 16);
            title.Size = new Size(380, 28);

            Label intro = new Label();
            intro.Text = "No config.ini was found. Create an instructor PIN to control breaks.\r\nConfig will be saved next to VsaEyeCare.exe.";
            intro.Location = new Point(20, 48);
            intro.Size = new Size(380, 36);

            Label pinLabel = new Label();
            pinLabel.Text = "Instructor PIN (min 4 characters):";
            pinLabel.Location = new Point(20, 96);
            pinLabel.Size = new Size(210, 22);

            _pinBox = new TextBox();
            _pinBox.PasswordChar = '●';
            _pinBox.Location = new Point(236, 94);
            _pinBox.Size = new Size(160, 24);

            Label confirmLabel = new Label();
            confirmLabel.Text = "Confirm PIN:";
            confirmLabel.Location = new Point(20, 130);
            confirmLabel.Size = new Size(210, 22);

            _confirmBox = new TextBox();
            _confirmBox.PasswordChar = '●';
            _confirmBox.Location = new Point(236, 128);
            _confirmBox.Size = new Size(160, 24);

            Label workLabel = new Label();
            workLabel.Text = "Work interval (minutes):";
            workLabel.Location = new Point(20, 170);
            workLabel.Size = new Size(210, 22);

            _workMinutesBox = new NumericUpDown();
            _workMinutesBox.Minimum = 1;
            _workMinutesBox.Maximum = 120;
            _workMinutesBox.Value = baseConfig.WorkMinutes;
            _workMinutesBox.Location = new Point(236, 168);
            _workMinutesBox.Size = new Size(80, 24);

            Label breakLabel = new Label();
            breakLabel.Text = "Break duration (seconds):";
            breakLabel.Location = new Point(20, 202);
            breakLabel.Size = new Size(210, 22);

            _breakSecondsBox = new NumericUpDown();
            _breakSecondsBox.Minimum = 10;
            _breakSecondsBox.Maximum = 600;
            _breakSecondsBox.Value = baseConfig.BreakSeconds;
            _breakSecondsBox.Location = new Point(236, 200);
            _breakSecondsBox.Size = new Size(80, 24);

            Label warnLabel = new Label();
            warnLabel.Text = "Warning countdown (seconds):";
            warnLabel.Location = new Point(20, 234);
            warnLabel.Size = new Size(210, 22);

            _warningSecondsBox = new NumericUpDown();
            _warningSecondsBox.Minimum = 0;
            _warningSecondsBox.Maximum = 300;
            _warningSecondsBox.Value = baseConfig.WarningSeconds;
            _warningSecondsBox.Location = new Point(236, 232);
            _warningSecondsBox.Size = new Size(80, 24);

            _errorLabel = new Label();
            _errorLabel.ForeColor = Color.Firebrick;
            _errorLabel.Location = new Point(20, 264);
            _errorLabel.Size = new Size(380, 20);

            Button okBtn = new Button();
            okBtn.Text = "Save && Start";
            okBtn.Location = new Point(204, 294);
            okBtn.Size = new Size(100, 30);
            okBtn.Click += delegate
            {
                string p1 = _pinBox.Text;
                string p2 = _confirmBox.Text;
                if (p1.Length < 4)
                {
                    _errorLabel.Text = "PIN must be at least 4 characters.";
                    return;
                }
                if (p1 != p2)
                {
                    _errorLabel.Text = "PIN entries do not match.";
                    return;
                }

                AppConfig cfg = baseConfig.Clone();
                cfg.WorkMinutes = (int)_workMinutesBox.Value;
                cfg.BreakSeconds = (int)_breakSecondsBox.Value;
                cfg.WarningSeconds = (int)_warningSecondsBox.Value;
                PinService.SetNewPin(cfg, p1);
                try
                {
                    cfg.SaveToFile(savePath);
                }
                catch (Exception ex)
                {
                    _errorLabel.Text = "Could not save config: " + ex.Message;
                    return;
                }
                ResultConfig = cfg;
                DialogResult = DialogResult.OK;
                Close();
            };

            Button cancelBtn = new Button();
            cancelBtn.Text = "Cancel";
            cancelBtn.DialogResult = DialogResult.Cancel;
            cancelBtn.Location = new Point(312, 294);
            cancelBtn.Size = new Size(84, 30);

            Controls.AddRange(new Control[] {
                title, intro, pinLabel, _pinBox, confirmLabel, _confirmBox,
                workLabel, _workMinutesBox, breakLabel, _breakSecondsBox,
                warnLabel, _warningSecondsBox, _errorLabel, okBtn, cancelBtn
            });

            AcceptButton = okBtn;
            CancelButton = cancelBtn;
        }
    }

    internal sealed class PinPromptForm : Form
    {
        private readonly AppConfig _config;
        private readonly PinGuard _guard;
        private readonly TextBox _pinBox;
        private readonly Label _statusLabel;
        private readonly Button _okBtn;
        private readonly Timer _cooldownTimer;

        public PinPromptForm(AppConfig config, PinGuard guard, bool duringBreak)
        {
            _config = config;
            _guard = guard;

            Text = "Instructor PIN Required";
            Font = DialogTheme.BaseFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(340, 170);

            Label header = new Label();
            header.Text = duringBreak ? "Enter Instructor PIN to unlock:" : "Enter Instructor PIN:";
            header.Font = DialogTheme.BoldFont;
            header.ForeColor = DialogTheme.HeaderColor;
            header.Location = new Point(20, 18);
            header.Size = new Size(300, 24);

            _pinBox = new TextBox();
            _pinBox.PasswordChar = '●';
            _pinBox.Location = new Point(20, 48);
            _pinBox.Size = new Size(298, 25);

            _statusLabel = new Label();
            _statusLabel.ForeColor = Color.Firebrick;
            _statusLabel.Location = new Point(20, 80);
            _statusLabel.Size = new Size(298, 36);

            _okBtn = new Button();
            _okBtn.Text = "Unlock";
            _okBtn.Location = new Point(144, 124);
            _okBtn.Size = new Size(84, 30);
            _okBtn.Click += OnSubmit;

            Button cancelBtn = new Button();
            cancelBtn.Text = "Cancel";
            cancelBtn.DialogResult = DialogResult.Cancel;
            cancelBtn.Location = new Point(234, 124);
            cancelBtn.Size = new Size(84, 30);

            Controls.AddRange(new Control[] { header, _pinBox, _statusLabel, _okBtn, cancelBtn });
            AcceptButton = _okBtn;
            CancelButton = cancelBtn;

            _cooldownTimer = new Timer();
            _cooldownTimer.Interval = 500;
            _cooldownTimer.Tick += delegate { RefreshCooldownState(); };
            _cooldownTimer.Start();

            RefreshCooldownState();
        }

        private void OnSubmit(object sender, EventArgs e)
        {
            PinAttemptResult res = _guard.Verify(_config, _pinBox.Text, DateTime.UtcNow);
            if (res == PinAttemptResult.Success)
            {
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            if (res == PinAttemptResult.NoPinConfigured)
            {
                _statusLabel.Text = "Config PIN is invalid or missing. Run Install.bat as Administrator to repair.";
                _okBtn.Enabled = false;
                return;
            }
            if (res == PinAttemptResult.LockedOut)
            {
                _pinBox.Clear();
                RefreshCooldownState();
                return;
            }
            int remaining = PinGuard.MaxAttempts - _guard.FailedAttempts;
            _statusLabel.Text = string.Format("Incorrect PIN. {0} attempt(s) left before cooldown.", remaining);
            _pinBox.SelectAll();
            _pinBox.Focus();
        }

        private void RefreshCooldownState()
        {
            if (!_config.HasValidPin)
            {
                _statusLabel.Text = "Config PIN is invalid or missing. Run Install.bat as Administrator to repair.";
                _okBtn.Enabled = false;
                _pinBox.Enabled = false;
                return;
            }

            int cooldown = _guard.GetCooldownRemainingSeconds(DateTime.UtcNow);
            if (cooldown > 0)
            {
                _okBtn.Enabled = false;
                _pinBox.Enabled = false;
                _statusLabel.Text = string.Format("Too many wrong PIN attempts. Wait {0}s.", cooldown);
            }
            else if (!_okBtn.Enabled)
            {
                _okBtn.Enabled = true;
                _pinBox.Enabled = true;
                _statusLabel.Text = string.Empty;
                _pinBox.Focus();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cooldownTimer.Stop();
                _cooldownTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class InstructorControlForm : Form
    {
        public InstructorAction SelectedAction { get; private set; }

        public InstructorControlForm(EyeCareState state, string statusSummary)
        {
            SelectedAction = InstructorAction.None;

            Text = "Vidyasagar EyeCare — Instructor Controls";
            Font = DialogTheme.BaseFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(370, 326);

            Label header = new Label();
            header.Text = "Instructor Controls";
            header.Font = DialogTheme.TitleFont;
            header.ForeColor = DialogTheme.HeaderColor;
            header.Location = new Point(20, 14);
            header.Size = new Size(330, 26);

            Label status = new Label();
            status.Text = statusSummary;
            status.ForeColor = Color.FromArgb(60, 82, 88);
            status.Location = new Point(20, 42);
            status.Size = new Size(330, 24);

            int y = 76;
            Button unlockBtn = MakeButton("Unlock Break Now", 20, y, 330, InstructorAction.UnlockNow);
            unlockBtn.Enabled = (state == EyeCareState.LockedBreak);
            y += 40;

            Label pauseLbl = new Label();
            pauseLbl.Text = "Pause breaks (for exams or demos):";
            pauseLbl.Location = new Point(20, y);
            pauseLbl.Size = new Size(330, 20);
            y += 22;

            Button p30 = MakeButton("30 min", 20, y, 76, InstructorAction.Pause30);
            Button p60 = MakeButton("60 min", 104, y, 76, InstructorAction.Pause60);
            Button p120 = MakeButton("120 min", 188, y, 76, InstructorAction.Pause120);
            Button pInd = MakeButton("Until Resume", 272, y, 78, InstructorAction.PauseIndefinite);
            y += 42;

            Button resumeBtn = MakeButton("Resume Breaks", 20, y, 160, InstructorAction.Resume);
            resumeBtn.Enabled = (state == EyeCareState.PausedByInstructor);

            Button testBtn = MakeButton("Trigger Break Now", 190, y, 160, InstructorAction.TriggerBreakNow);
            y += 42;

            Button settingsBtn = MakeButton("Settings...", 20, y, 160, InstructorAction.OpenSettings);
            Button exitBtn = MakeButton("Exit Utility", 190, y, 160, InstructorAction.ExitApp);
            exitBtn.ForeColor = Color.Firebrick;
            y += 48;

            Button closeBtn = new Button();
            closeBtn.Text = "Close";
            closeBtn.DialogResult = DialogResult.Cancel;
            closeBtn.Location = new Point(266, y);
            closeBtn.Size = new Size(84, 30);

            Controls.AddRange(new Control[] {
                header, status, unlockBtn, pauseLbl, p30, p60, p120, pInd,
                resumeBtn, testBtn, settingsBtn, exitBtn, closeBtn
            });
            CancelButton = closeBtn;
        }

        private Button MakeButton(string text, int x, int y, int width, InstructorAction action)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(width, 32);
            btn.Click += delegate
            {
                SelectedAction = action;
                DialogResult = DialogResult.OK;
                Close();
            };
            return btn;
        }
    }

    internal sealed class SettingsForm : Form
    {
        private readonly AppConfig _working;
        private readonly string _targetPath;
        private readonly bool _canWrite;

        private readonly TextBox _orgBox;
        private readonly TextBox _titleBox;
        private readonly TextBox _msgBox;
        private readonly NumericUpDown _workBox;
        private readonly NumericUpDown _warnBox;
        private readonly NumericUpDown _breakBox;
        private readonly NumericUpDown _idlePauseBox;
        private readonly NumericUpDown _idleResetBox;
        private readonly CheckBox _soundCheck;
        private readonly TextBox _hotkeyBox;
        private readonly TextBox _newPinBox;
        private readonly TextBox _confirmPinBox;
        private readonly Label _errorLabel;

        public AppConfig UpdatedConfig { get; private set; }

        public SettingsForm(AppConfig current)
        {
            _working = current.Clone();
            _targetPath = string.IsNullOrEmpty(current.SourcePath) ? AppConfig.ProgramDataConfigPath : current.SourcePath;
            _canWrite = CanWriteConfig(_targetPath);

            Text = "Vidyasagar EyeCare — Settings";
            Font = DialogTheme.BaseFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 496);

            int y = 16;
            if (!_canWrite)
            {
                Label ro = new Label();
                ro.Text = "Read-only: run Install.bat or launch as Administrator to edit ProgramData settings.";
                ro.BackColor = Color.FromArgb(255, 243, 205);
                ro.ForeColor = Color.FromArgb(102, 77, 3);
                ro.Padding = new Padding(6, 4, 6, 4);
                ro.Location = new Point(18, y);
                ro.Size = new Size(424, 34);
                Controls.Add(ro);
                y += 42;
            }

            _orgBox = AddTextRow("Organization:", _working.OrgName, ref y);
            _titleBox = AddTextRow("Break headline:", _working.BreakTitle, ref y);
            _msgBox = AddTextRow("Break message:", _working.BreakMessage, ref y);
            _workBox = AddNumRow("Work interval (min):", _working.WorkMinutes, 1, 120, ref y);
            _warnBox = AddNumRow("Warning before break (s):", _working.WarningSeconds, 0, 300, ref y);
            _breakBox = AddNumRow("Break duration (s):", _working.BreakSeconds, 10, 600, ref y);
            _idlePauseBox = AddNumRow("Idle pause (s, 0=off):", _working.IdlePauseSeconds, 0, 3600, ref y);
            _idleResetBox = AddNumRow("Idle reset (s, 0=off):", _working.IdleResetSeconds, 0, 7200, ref y);

            _soundCheck = new CheckBox();
            _soundCheck.Text = "Play subtle sound at break start / end";
            _soundCheck.Checked = _working.PlaySound;
            _soundCheck.Location = new Point(194, y);
            _soundCheck.Size = new Size(250, 24);
            Controls.Add(_soundCheck);
            y += 30;

            _hotkeyBox = AddTextRow("Instructor hotkey:", _working.HotkeyText, ref y);

            _newPinBox = AddTextRow("New PIN (optional):", string.Empty, ref y);
            _newPinBox.PasswordChar = '●';
            _confirmPinBox = AddTextRow("Confirm new PIN:", string.Empty, ref y);
            _confirmPinBox.PasswordChar = '●';

            _errorLabel = new Label();
            _errorLabel.ForeColor = Color.Firebrick;
            _errorLabel.Location = new Point(18, y);
            _errorLabel.Size = new Size(424, 22);
            Controls.Add(_errorLabel);
            y += 28;

            Button saveBtn = new Button();
            saveBtn.Text = "Save";
            saveBtn.Enabled = _canWrite;
            saveBtn.Location = new Point(268, y);
            saveBtn.Size = new Size(84, 30);
            saveBtn.Click += OnSave;

            Button cancelBtn = new Button();
            cancelBtn.Text = "Close";
            cancelBtn.DialogResult = DialogResult.Cancel;
            cancelBtn.Location = new Point(358, y);
            cancelBtn.Size = new Size(84, 30);

            Controls.Add(saveBtn);
            Controls.Add(cancelBtn);
            AcceptButton = saveBtn;
            CancelButton = cancelBtn;

            ClientSize = new Size(460, y + 46);
        }

        private TextBox AddTextRow(string label, string value, ref int y)
        {
            Label lbl = new Label();
            lbl.Text = label;
            lbl.Location = new Point(18, y + 2);
            lbl.Size = new Size(170, 22);
            TextBox tb = new TextBox();
            tb.Text = value;
            tb.Location = new Point(194, y);
            tb.Size = new Size(248, 24);
            tb.Enabled = _canWrite;
            Controls.Add(lbl);
            Controls.Add(tb);
            y += 31;
            return tb;
        }

        private NumericUpDown AddNumRow(string label, int value, int min, int max, ref int y)
        {
            Label lbl = new Label();
            lbl.Text = label;
            lbl.Location = new Point(18, y + 2);
            lbl.Size = new Size(170, 22);
            NumericUpDown num = new NumericUpDown();
            num.Minimum = min;
            num.Maximum = max;
            num.Value = Math.Max(min, Math.Min(max, value));
            num.Location = new Point(194, y);
            num.Size = new Size(92, 24);
            num.Enabled = _canWrite;
            Controls.Add(lbl);
            Controls.Add(num);
            y += 31;
            return num;
        }

        private void OnSave(object sender, EventArgs e)
        {
            HotkeyChord parsed;
            if (!HotkeyChord.TryParse(_hotkeyBox.Text, out parsed))
            {
                _errorLabel.Text = "Invalid hotkey. Example: Ctrl+Alt+Shift+E";
                return;
            }

            if (_idlePauseBox.Value > 0 && _idleResetBox.Value > 0 && _idleResetBox.Value < _idlePauseBox.Value)
            {
                _errorLabel.Text = "Idle reset must be >= idle pause (or 0 to disable).";
                return;
            }

            if (_newPinBox.Text.Length > 0 || _confirmPinBox.Text.Length > 0)
            {
                if (_newPinBox.Text.Length < 4)
                {
                    _errorLabel.Text = "New PIN must be at least 4 characters.";
                    return;
                }
                if (_newPinBox.Text != _confirmPinBox.Text)
                {
                    _errorLabel.Text = "New PIN entries do not match.";
                    return;
                }
                PinService.SetNewPin(_working, _newPinBox.Text);
            }

            if (!string.IsNullOrEmpty(_orgBox.Text.Trim())) _working.OrgName = _orgBox.Text.Trim();
            if (!string.IsNullOrEmpty(_titleBox.Text.Trim())) _working.BreakTitle = _titleBox.Text.Trim();
            if (!string.IsNullOrEmpty(_msgBox.Text.Trim())) _working.BreakMessage = _msgBox.Text.Trim();
            _working.WorkMinutes = (int)_workBox.Value;
            _working.WarningSeconds = (int)_warnBox.Value;
            _working.BreakSeconds = (int)_breakBox.Value;
            _working.IdlePauseSeconds = (int)_idlePauseBox.Value;
            _working.IdleResetSeconds = (int)_idleResetBox.Value;
            _working.PlaySound = _soundCheck.Checked;
            _working.HotkeyText = _hotkeyBox.Text.Trim();

            try
            {
                _working.SaveToFile(_targetPath);
            }
            catch (Exception ex)
            {
                _errorLabel.Text = "Failed to save: " + ex.Message;
                return;
            }

            UpdatedConfig = _working;
            DialogResult = DialogResult.OK;
            Close();
        }

        private static bool CanWriteConfig(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    using (FileStream fs = File.Open(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                    {
                        return fs.CanWrite;
                    }
                }
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    string probe = Path.Combine(dir, ".write_test_" + Guid.NewGuid().ToString("N"));
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}
