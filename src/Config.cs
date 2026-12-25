using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VidyasagarEyeCare
{
    public sealed class AppConfig
    {
        public string OrgName { get; set; }
        public string BreakTitle { get; set; }
        public string BreakMessage { get; set; }
        public int WorkMinutes { get; set; }
        public int WarningSeconds { get; set; }
        public int BreakSeconds { get; set; }
        public int IdlePauseSeconds { get; set; }
        public int IdleResetSeconds { get; set; }
        public bool PlaySound { get; set; }
        public string HotkeyText { get; set; }
        public string SourcePath { get; set; }
        public List<string> Warnings { get; private set; }

        public AppConfig()
        {
            OrgName = "Vidyasagar Academy";
            BreakTitle = "Time to Rest Your Eyes";
            BreakMessage = "Look at something far away (20+ feet) and blink slowly.";
            WorkMinutes = 20;
            WarningSeconds = 30;
            BreakSeconds = 60;
            IdlePauseSeconds = 180;
            IdleResetSeconds = 300;
            PlaySound = false;
            HotkeyText = "Ctrl+Alt+Shift+E";
            SourcePath = string.Empty;
            Warnings = new List<string>();
        }

        public HotkeyChord GetHotkeyChord()
        {
            HotkeyChord chord;
            if (HotkeyChord.TryParse(HotkeyText, out chord))
            {
                return chord;
            }
            return HotkeyChord.DefaultChord();
        }

        public static AppConfig LoadDefault()
        {
            return new AppConfig();
        }

        public static string ProgramDataConfigPath
        {
            get
            {
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                return Path.Combine(Path.Combine(programData, "VidyasagarEyeCare"), "config.ini");
            }
        }

        public static string ResolveConfigPath(string exeDir)
        {
            string programDataPath = ProgramDataConfigPath;
            if (File.Exists(programDataPath))
            {
                return programDataPath;
            }
            if (!string.IsNullOrEmpty(exeDir))
            {
                string portablePath = Path.Combine(exeDir, "config.ini");
                if (File.Exists(portablePath))
                {
                    return portablePath;
                }
            }
            return null;
        }

        public static AppConfig LoadFromFile(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            return LoadFromIni(text, path);
        }

        public static AppConfig LoadFromIni(string text, string sourcePath)
        {
            AppConfig cfg = new AppConfig();
            cfg.SourcePath = sourcePath ?? string.Empty;
            if (string.IsNullOrEmpty(text))
            {
                return cfg;
            }

            if (text.Length > 0 && text[0] == '\uFEFF')
            {
                text = text.Substring(1);
            }

            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("["))
                {
                    continue;
                }

                int eqIndex = line.IndexOf('=');
                if (eqIndex <= 0)
                {
                    cfg.Warnings.Add(string.Format("Ignored malformed config line: {0}", line));
                    continue;
                }

                string key = line.Substring(0, eqIndex).Trim().ToLowerInvariant();
                string value = line.Substring(eqIndex + 1).Trim();
                ApplySetting(cfg, key, value);
            }

            if (cfg.IdlePauseSeconds > 0 && cfg.IdleResetSeconds > 0 && cfg.IdleResetSeconds < cfg.IdlePauseSeconds)
            {
                cfg.Warnings.Add(string.Format(
                    "idle_reset_seconds ({0}) was lower than idle_pause_seconds ({1}); clamped to {1}.",
                    cfg.IdleResetSeconds,
                    cfg.IdlePauseSeconds));
                cfg.IdleResetSeconds = cfg.IdlePauseSeconds;
            }

            HotkeyChord parsedChord;
            if (!HotkeyChord.TryParse(cfg.HotkeyText, out parsedChord))
            {
                cfg.Warnings.Add(string.Format("Invalid hotkey '{0}'; using Ctrl+Alt+Shift+E.", cfg.HotkeyText));
                cfg.HotkeyText = "Ctrl+Alt+Shift+E";
            }

            return cfg;
        }

        private static void ApplySetting(AppConfig cfg, string key, string value)
        {
            switch (key)
            {
                case "org_name":
                    if (!string.IsNullOrEmpty(value)) cfg.OrgName = value;
                    break;
                case "break_title":
                    if (!string.IsNullOrEmpty(value)) cfg.BreakTitle = value;
                    break;
                case "break_message":
                    if (!string.IsNullOrEmpty(value)) cfg.BreakMessage = value;
                    break;
                case "work_minutes":
                    cfg.WorkMinutes = ParseClampedInt(cfg, key, value, cfg.WorkMinutes, 1, 120);
                    break;
                case "warning_seconds":
                    cfg.WarningSeconds = ParseClampedInt(cfg, key, value, cfg.WarningSeconds, 0, 300);
                    break;
                case "break_seconds":
                    cfg.BreakSeconds = ParseClampedInt(cfg, key, value, cfg.BreakSeconds, 10, 600);
                    break;
                case "idle_pause_seconds":
                    cfg.IdlePauseSeconds = ParseOptionalClampedInt(cfg, key, value, cfg.IdlePauseSeconds, 30, 3600);
                    break;
                case "idle_reset_seconds":
                    cfg.IdleResetSeconds = ParseOptionalClampedInt(cfg, key, value, cfg.IdleResetSeconds, 30, 7200);
                    break;
                case "play_sound":
                    cfg.PlaySound = ParseBool(cfg, key, value, cfg.PlaySound);
                    break;
                case "hotkey":
                    if (!string.IsNullOrEmpty(value)) cfg.HotkeyText = value;
                    break;
                default:
                    break;
            }
        }

        private static int ParseClampedInt(AppConfig cfg, string key, string value, int fallback, int min, int max)
        {
            int parsed;
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                cfg.Warnings.Add(string.Format("Invalid integer for {0} ('{1}'); using {2}.", key, value, fallback));
                return fallback;
            }
            if (parsed < min)
            {
                cfg.Warnings.Add(string.Format("{0} ({1}) below minimum; clamped to {2}.", key, parsed, min));
                return min;
            }
            if (parsed > max)
            {
                cfg.Warnings.Add(string.Format("{0} ({1}) above maximum; clamped to {2}.", key, parsed, max));
                return max;
            }
            return parsed;
        }

        private static int ParseOptionalClampedInt(AppConfig cfg, string key, string value, int fallback, int min, int max)
        {
            int parsed;
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                cfg.Warnings.Add(string.Format("Invalid integer for {0} ('{1}'); using {2}.", key, value, fallback));
                return fallback;
            }
            if (parsed <= 0)
            {
                return 0;
            }
            if (parsed < min)
            {
                cfg.Warnings.Add(string.Format("{0} ({1}) below minimum; clamped to {2}.", key, parsed, min));
                return min;
            }
            if (parsed > max)
            {
                cfg.Warnings.Add(string.Format("{0} ({1}) above maximum; clamped to {2}.", key, parsed, max));
                return max;
            }
            return parsed;
        }

        private static bool ParseBool(AppConfig cfg, string key, string value, bool fallback)
        {
            string lower = value.ToLowerInvariant();
            if (lower == "true" || lower == "1" || lower == "yes" || lower == "on") return true;
            if (lower == "false" || lower == "0" || lower == "no" || lower == "off") return false;
            cfg.Warnings.Add(string.Format("Invalid boolean for {0} ('{1}'); using {2}.", key, value, fallback));
            return fallback;
        }
    }

    public sealed class HotkeyChord
    {
        public bool Ctrl { get; private set; }
        public bool Alt { get; private set; }
        public bool Shift { get; private set; }
        public Keys Key { get; private set; }
        public string RawText { get; private set; }

        public HotkeyChord(bool ctrl, bool alt, bool shift, Keys key, string rawText)
        {
            Ctrl = ctrl;
            Alt = alt;
            Shift = shift;
            Key = key;
            RawText = rawText;
        }

        public static HotkeyChord DefaultChord()
        {
            return new HotkeyChord(true, true, true, Keys.E, "Ctrl+Alt+Shift+E");
        }

        public static bool TryParse(string text, out HotkeyChord chord)
        {
            chord = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            string[] parts = text.Split('+');
            bool ctrl = false;
            bool alt = false;
            bool shift = false;
            Keys mainKey = Keys.None;

            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) return false;

                string lower = part.ToLowerInvariant();
                if (lower == "ctrl" || lower == "control")
                {
                    ctrl = true;
                }
                else if (lower == "alt")
                {
                    alt = true;
                }
                else if (lower == "shift")
                {
                    shift = true;
                }
                else
                {
                    if (mainKey != Keys.None)
                    {
                        return false;
                    }
                    Keys parsed;
                    if (!Enum.TryParse<Keys>(part, true, out parsed) || parsed == Keys.None)
                    {
                        return false;
                    }
                    if (parsed == Keys.ControlKey || parsed == Keys.LControlKey || parsed == Keys.RControlKey ||
                        parsed == Keys.Menu || parsed == Keys.LMenu || parsed == Keys.RMenu ||
                        parsed == Keys.ShiftKey || parsed == Keys.LShiftKey || parsed == Keys.RShiftKey ||
                        parsed == Keys.LWin || parsed == Keys.RWin)
                    {
                        return false;
                    }
                    if ((int)parsed <= 0 || (int)parsed > 255)
                    {
                        return false;
                    }
                    mainKey = parsed;
                }
            }

            if ((!ctrl && !alt && !shift) || mainKey == Keys.None)
            {
                return false;
            }

            chord = new HotkeyChord(ctrl, alt, shift, mainKey, text.Trim());
            return true;
        }

        public bool Matches(bool ctrl, bool alt, bool shift, int vkCode)
        {
            return Ctrl == ctrl && Alt == alt && Shift == shift && (int)Key == vkCode;
        }
    }

    public static class Logger
    {
        private const long MaxBytes = 262144;
        private static readonly object SyncLock = new object();

        public static string LogPath
        {
            get
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(Path.Combine(localAppData, "VidyasagarEyeCare"), "eyecare.log");
            }
        }

        public static void Write(string level, string message)
        {
            try
            {
                lock (SyncLock)
                {
                    string path = LogPath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    FileInfo info = new FileInfo(path);
                    if (info.Exists && info.Length >= MaxBytes)
                    {
                        string oldPath = path + ".old";
                        if (File.Exists(oldPath))
                        {
                            File.Delete(oldPath);
                        }
                        File.Move(path, oldPath);
                    }

                    string line = string.Format(
                        "{0:yyyy-MM-dd HH:mm:ss} [{1}] {2}\r\n",
                        DateTime.Now,
                        level ?? "INFO",
                        message ?? string.Empty);
                    File.AppendAllText(path, line, Encoding.UTF8);
                }
            }
            catch
            {
                // Logging must never crash the utility.
            }
        }
    }
}
