using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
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
        public string PinSaltBase64 { get; set; }
        public string PinHashBase64 { get; set; }
        public int PinIterations { get; set; }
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
            PinSaltBase64 = string.Empty;
            PinHashBase64 = string.Empty;
            PinIterations = PinService.DefaultIterations;
            SourcePath = string.Empty;
            Warnings = new List<string>();
        }

        public bool HasValidPin
        {
            get
            {
                if (string.IsNullOrEmpty(PinSaltBase64) || string.IsNullOrEmpty(PinHashBase64))
                {
                    return false;
                }
                if (PinIterations < 10000)
                {
                    return false;
                }
                try
                {
                    byte[] salt = Convert.FromBase64String(PinSaltBase64.Trim());
                    byte[] hash = Convert.FromBase64String(PinHashBase64.Trim());
                    return salt.Length >= 16 && hash.Length >= 16;
                }
                catch (FormatException)
                {
                    return false;
                }
            }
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

        public AppConfig Clone()
        {
            AppConfig copy = new AppConfig();
            copy.OrgName = OrgName;
            copy.BreakTitle = BreakTitle;
            copy.BreakMessage = BreakMessage;
            copy.WorkMinutes = WorkMinutes;
            copy.WarningSeconds = WarningSeconds;
            copy.BreakSeconds = BreakSeconds;
            copy.IdlePauseSeconds = IdlePauseSeconds;
            copy.IdleResetSeconds = IdleResetSeconds;
            copy.PlaySound = PlaySound;
            copy.HotkeyText = HotkeyText;
            copy.PinSaltBase64 = PinSaltBase64;
            copy.PinHashBase64 = PinHashBase64;
            copy.PinIterations = PinIterations;
            copy.SourcePath = SourcePath;
            return copy;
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
                case "pin_salt":
                    cfg.PinSaltBase64 = value;
                    break;
                case "pin_hash":
                    cfg.PinHashBase64 = value;
                    break;
                case "pin_iterations":
                    cfg.PinIterations = ParseClampedInt(cfg, key, value, PinService.DefaultIterations, 10000, 1000000);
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

        public string ToIniString()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Vidyasagar EyeCare Configuration");
            sb.AppendLine("# Edit via Install.bat or Instructor Settings (Administrator required for ProgramData).");
            sb.AppendLine();
            sb.AppendFormat("org_name={0}\r\n", SanitizeLine(OrgName));
            sb.AppendFormat("break_title={0}\r\n", SanitizeLine(BreakTitle));
            sb.AppendFormat("break_message={0}\r\n", SanitizeLine(BreakMessage));
            sb.AppendFormat("work_minutes={0}\r\n", WorkMinutes);
            sb.AppendFormat("warning_seconds={0}\r\n", WarningSeconds);
            sb.AppendFormat("break_seconds={0}\r\n", BreakSeconds);
            sb.AppendFormat("idle_pause_seconds={0}\r\n", IdlePauseSeconds);
            sb.AppendFormat("idle_reset_seconds={0}\r\n", IdleResetSeconds);
            sb.AppendFormat("play_sound={0}\r\n", PlaySound ? "true" : "false");
            sb.AppendFormat("hotkey={0}\r\n", SanitizeLine(HotkeyText));
            sb.AppendLine();
            sb.AppendLine("# Instructor PIN hash (PBKDF2-SHA1). Never store plaintext PIN here.");
            sb.AppendFormat("pin_salt={0}\r\n", PinSaltBase64 ?? string.Empty);
            sb.AppendFormat("pin_hash={0}\r\n", PinHashBase64 ?? string.Empty);
            sb.AppendFormat("pin_iterations={0}\r\n", PinIterations);
            return sb.ToString();
        }

        private static string SanitizeLine(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Replace("\r", " ").Replace("\n", " ").Trim();
        }

        public void SaveToFile(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            Encoding utf8NoBom = new UTF8Encoding(false);
            File.WriteAllText(path, ToIniString(), utf8NoBom);
            SourcePath = path;
        }
    }

    public sealed class HotkeyChord
    {
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;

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

        public uint GetWin32Modifiers()
        {
            uint mods = MOD_NOREPEAT;
            if (Ctrl) mods |= MOD_CONTROL;
            if (Alt) mods |= MOD_ALT;
            if (Shift) mods |= MOD_SHIFT;
            return mods;
        }
    }

    public static class PinService
    {
        public const int DefaultIterations = 100000;
        public const int SaltBytes = 16;
        public const int HashBytes = 32;

        public static void SetNewPin(AppConfig cfg, string pin)
        {
            if (cfg == null) throw new ArgumentNullException("cfg");
            if (string.IsNullOrEmpty(pin)) throw new ArgumentException("PIN cannot be empty.", "pin");

            byte[] salt = new byte[SaltBytes];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
            }

            byte[] pinBytes = Encoding.UTF8.GetBytes(pin);
            byte[] hash;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(pinBytes, salt, DefaultIterations))
            {
                hash = kdf.GetBytes(HashBytes);
            }

            cfg.PinSaltBase64 = Convert.ToBase64String(salt);
            cfg.PinHashBase64 = Convert.ToBase64String(hash);
            cfg.PinIterations = DefaultIterations;
        }

        public static bool VerifyPin(AppConfig cfg, string pin)
        {
            if (cfg == null || !cfg.HasValidPin || pin == null)
            {
                return false;
            }

            byte[] salt;
            byte[] expectedHash;
            try
            {
                salt = Convert.FromBase64String(cfg.PinSaltBase64.Trim());
                expectedHash = Convert.FromBase64String(cfg.PinHashBase64.Trim());
            }
            catch (FormatException)
            {
                return false;
            }

            byte[] pinBytes = Encoding.UTF8.GetBytes(pin);
            byte[] actualHash;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(pinBytes, salt, cfg.PinIterations))
            {
                actualHash = kdf.GetBytes(expectedHash.Length);
            }

            return ConstantTimeEquals(expectedHash, actualHash);
        }

        public static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }

    public enum PinAttemptResult
    {
        Success,
        InvalidPin,
        LockedOut,
        NoPinConfigured
    }

    public sealed class PinGuard
    {
        public const int MaxAttempts = 5;
        public const int CooldownSeconds = 30;

        private int _failedAttempts;
        private DateTime? _cooldownUntilUtc;

        public int FailedAttempts
        {
            get { return _failedAttempts; }
        }

        public int GetCooldownRemainingSeconds(DateTime utcNow)
        {
            if (!_cooldownUntilUtc.HasValue)
            {
                return 0;
            }
            double remaining = (_cooldownUntilUtc.Value - utcNow).TotalSeconds;
            if (remaining <= 0)
            {
                return 0;
            }
            return (int)Math.Ceiling(remaining);
        }

        public PinAttemptResult Verify(AppConfig cfg, string pin, DateTime utcNow)
        {
            if (_cooldownUntilUtc.HasValue)
            {
                if (utcNow < _cooldownUntilUtc.Value)
                {
                    return PinAttemptResult.LockedOut;
                }
                _cooldownUntilUtc = null;
                _failedAttempts = 0;
            }

            if (cfg == null || !cfg.HasValidPin)
            {
                return PinAttemptResult.NoPinConfigured;
            }

            if (PinService.VerifyPin(cfg, pin))
            {
                _failedAttempts = 0;
                _cooldownUntilUtc = null;
                return PinAttemptResult.Success;
            }

            _failedAttempts++;
            if (_failedAttempts >= MaxAttempts)
            {
                _cooldownUntilUtc = utcNow.AddSeconds(CooldownSeconds);
                return PinAttemptResult.LockedOut;
            }

            return PinAttemptResult.InvalidPin;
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
