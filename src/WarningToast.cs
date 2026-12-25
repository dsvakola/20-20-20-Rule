using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace VidyasagarEyeCare
{
    internal sealed class WarningToast : Form
    {
        private static readonly Color ToastBg = Color.FromArgb(20, 42, 49);
        private static readonly Color ToastBorder = Color.FromArgb(94, 196, 182);
        private static readonly Color TextColor = Color.FromArgb(232, 243, 241);
        private static readonly Color AccentColor = Color.FromArgb(94, 196, 182);
        private static readonly Color MutedColor = Color.FromArgb(150, 183, 179);

        private int _secondsLeft;
        private string _orgName;
        private bool _testMode;

        public WarningToast()
        {
            _orgName = "Vidyasagar Academy";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Width = 360;
            Height = 72;
            BackColor = ToastBg;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();
            ApplyRoundedRegion();
            PositionBottomRight();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        private void ApplyRoundedRegion()
        {
            using (GraphicsPath path = IconGenerator.RoundedRect(new RectangleF(0, 0, Width, Height), 14f))
            {
                Region oldRegion = Region;
                Region = new Region(path);
                if (oldRegion != null) oldRegion.Dispose();
            }
        }

        public void PositionBottomRight()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 18, wa.Bottom - Height - 18);
        }

        public void ShowOrUpdate(int secondsLeft, string orgName, bool testMode)
        {
            _secondsLeft = Math.Max(0, secondsLeft);
            _orgName = orgName ?? "Vidyasagar Academy";
            _testMode = testMode;
            PositionBottomRight();

            if (!Visible)
            {
                Show();
                if (IsHandleCreated)
                {
                    NativeMethods.SetWindowPos(
                        Handle,
                        NativeMethods.HWND_TOPMOST,
                        Left,
                        Top,
                        Width,
                        Height,
                        NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(ToastBg);

            using (GraphicsPath borderPath = IconGenerator.RoundedRect(new RectangleF(1f, 1f, Width - 3f, Height - 3f), 13f))
            using (Pen borderPen = new Pen(ToastBorder, 1.5f))
            {
                g.DrawPath(borderPen, borderPath);
            }

            // Accent indicator dot
            using (SolidBrush dotBrush = new SolidBrush(AccentColor))
            {
                g.FillEllipse(dotBrush, 18, 29, 14, 14);
            }

            using (Font mainFont = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            using (Font subFont = new Font("Segoe UI", 8.5f, FontStyle.Regular))
            using (SolidBrush mainBrush = new SolidBrush(TextColor))
            using (SolidBrush subBrush = new SolidBrush(MutedColor))
            {
                string headline = string.Format("Eye break in {0}s — save your work", _secondsLeft);
                string sub = _testMode ? (_orgName + " (TEST MODE)") : _orgName;
                g.DrawString(headline, mainFont, mainBrush, 44f, 16f);
                g.DrawString(sub, subFont, subBrush, 44f, 40f);
            }
        }
    }
}
