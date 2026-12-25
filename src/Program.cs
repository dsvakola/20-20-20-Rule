using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace VidyasagarEyeCare
{
    internal static class Program
    {
        public const string AppVersion = "1.0.0";
        private static TrayAppContext _activeContext;

        [STAThread]
        private static int Main(string[] args)
        {
            bool testMode = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = (args[i] ?? string.Empty).Trim().ToLowerInvariant();
                    if (arg == "--version" || arg == "-v")
                    {
                        MessageBox.Show("Vidyasagar EyeCare v" + AppVersion, "Vidyasagar EyeCare", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return 0;
                    }
                    if (arg == "--test")
                    {
                        testMode = true;
                    }
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\VidyasagarEyeCare_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    if (testMode)
                    {
                        MessageBox.Show(
                            "Vidyasagar EyeCare is already running in this session.\r\nUse Instructor Controls to trigger a break or exit first.",
                            "Vidyasagar EyeCare",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    Logger.Write("ERROR", "Unhandled UI exception: " + e.Exception);
                    SafeEmergencyCleanup();
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    Logger.Write("ERROR", "Unhandled domain exception: " + e.ExceptionObject);
                    SafeEmergencyCleanup();
                };

                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string configPath = AppConfig.ResolveConfigPath(exeDir);
                AppConfig config;

                if (configPath == null)
                {
                    string portableSavePath = Path.Combine(exeDir, "config.ini");
                    using (FirstRunPinForm setup = new FirstRunPinForm(AppConfig.LoadDefault(), portableSavePath))
                    {
                        if (setup.ShowDialog() != DialogResult.OK || setup.ResultConfig == null)
                        {
                            return 0;
                        }
                        config = setup.ResultConfig;
                    }
                }
                else
                {
                    try
                    {
                        config = AppConfig.LoadFromFile(configPath);
                    }
                    catch (Exception ex)
                    {
                        Logger.Write("ERROR", "Failed to read config.ini: " + ex.Message);
                        config = AppConfig.LoadDefault();
                        config.SourcePath = configPath;
                    }

                    for (int i = 0; i < config.Warnings.Count; i++)
                    {
                        Logger.Write("WARN", config.Warnings[i]);
                    }
                    if (!config.HasValidPin)
                    {
                        Logger.Write("ERROR", "Config PIN is missing or invalid; running fail-closed (breaks active, PIN controls disabled).");
                    }
                }

                TrayAppContext context = new TrayAppContext(config, testMode);
                _activeContext = context;
                try
                {
                    Application.Run(context);
                }
                finally
                {
                    SafeEmergencyCleanup();
                    context.Dispose();
                    _activeContext = null;
                }
            }

            return 0;
        }

        private static void SafeEmergencyCleanup()
        {
            TrayAppContext ctx = _activeContext;
            if (ctx != null)
            {
                try
                {
                    ctx.ForceEmergencyCleanup();
                }
                catch { }
            }
        }
    }
}
