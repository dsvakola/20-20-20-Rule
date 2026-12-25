using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace VidyasagarEyeCare
{
    internal sealed class OverlayForm : Form
    {
        private static readonly Color BgColor = Color.FromArgb(14, 29, 34);
        private static readonly Color CardColor = Color.FromArgb(22, 44, 51);
        private static readonly Color CardBorder = Color.FromArgb(36, 71, 81);
        private static readonly Color TextPrimary = Color.FromArgb(232, 243, 241);
        private static readonly Color TextMuted = Color.FromArgb(150, 183, 179);
        private static readonly Color RingTrack = Color.FromArgb(34, 63, 71);
        private static readonly Color RingAccent = Color.FromArgb(94, 196, 182);
        private static readonly Color TestBadgeBg = Color.FromArgb(92, 74, 30);
        private static readonly Color TestBadgeText = Color.FromArgb(255, 224, 140);

        private readonly bool _isPrimary;
        private Rectangle _targetBounds;
        private AppConfig _config;
        private bool _testMode;
        private double _remainingSeconds;
        private double _totalSeconds;
        private int _lastDisplayedSecond = -1;
        private bool _allowClose;

        public OverlayForm(Screen screen, bool isPrimary, AppConfig config, bool testMode, double remainingSeconds, double totalSeconds)
        {
            _isPrimary = isPrimary;
            _targetBounds = screen.Bounds;
            _config = config;
            _testMode = testMode;
            _remainingSeconds = remainingSeconds;
            _totalSeconds = Math.Max(1.0, totalSeconds);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = _targetBounds;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = BgColor;
            KeyPreview = true;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UpdateStyles();
        }

        public bool AllowClose
        {
            get { return _allowClose; }
            set { _allowClose = value; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = _targetBounds;
            EnforceTopMost();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        public void SetTargetBounds(Rectangle bounds)
        {
            _targetBounds = bounds;
            Bounds = bounds;
            EnforceTopMost();
            Invalidate();
        }

        public void EnforceTopMost()
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                _targetBounds.X,
                _targetBounds.Y,
                _targetBounds.Width,
                _targetBounds.Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        public void UpdateProgress(double remainingSeconds, double totalSeconds, AppConfig config, bool testMode)
        {
            _remainingSeconds = Math.Max(0.0, remainingSeconds);
            _totalSeconds = Math.Max(1.0, totalSeconds);
            _config = config;
            _testMode = testMode;

            int sec = (int)Math.Ceiling(_remainingSeconds);
            if (sec != _lastDisplayedSecond)
            {
                _lastDisplayedSecond = sec;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BgColor);

            float w = ClientSize.Width;
            float h = ClientSize.Height;
            float scale = Math.Max(0.65f, Math.Min(1.35f, Math.Min(w / 1366f, h / 768f)));

            int displaySec = Math.Max(0, (int)Math.Ceiling(_remainingSeconds));
            int mins = displaySec / 60;
            int secs = displaySec % 60;
            string countdownText = string.Format("{0:00}:{1:00}", mins, secs);
            float progress = (float)Math.Max(0.0, Math.Min(1.0, _remainingSeconds / _totalSeconds));

            // Soft subtle ambient glow behind center
            float glowSize = Math.Min(w, h) * 0.85f;
            using (GraphicsPath glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse((w - glowSize) / 2f, (h - glowSize) / 2f, glowSize, glowSize);
                using (PathGradientBrush pgb = new PathGradientBrush(glowPath))
                {
                    pgb.CenterColor = Color.FromArgb(24, 94, 196, 182);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, 14, 29, 34) };
                    g.FillPath(pgb, glowPath);
                }
            }

            if (_isPrimary)
            {
                DrawPrimaryCard(g, w, h, scale, countdownText, progress);
            }
            else
            {
                DrawSecondaryOverlay(g, w, h, scale, countdownText, progress);
            }
        }

        private void DrawPrimaryCard(Graphics g, float w, float h, float scale, string countdownText, float progress)
        {
            float cardW = Math.Min(w - 64f, 680f * scale);
            float cardH = Math.Min(h - 64f, 520f * scale);
            float cardX = (w - cardW) / 2f;
            float cardY = (h - cardH) / 2f;
            RectangleF cardRect = new RectangleF(cardX, cardY, cardW, cardH);

            using (GraphicsPath cardPath = IconGenerator.RoundedRect(cardRect, 24f * scale))
            using (SolidBrush cardBrush = new SolidBrush(CardColor))
            using (Pen borderPen = new Pen(CardBorder, 1.5f))
            {
                g.FillPath(cardBrush, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            center.LineAlignment = StringAlignment.Center;

            float curY = cardY + 38f * scale;

            // Org header
            using (Font orgFont = new Font("Segoe UI", 11f * scale, FontStyle.Bold))
            using (SolidBrush accentBrush = new SolidBrush(RingAccent))
            {
                string org = (_config.OrgName ?? "Vidyasagar Academy").ToUpperInvariant();
                g.DrawString(org, orgFont, accentBrush, new RectangleF(cardX + 24f, curY, cardW - 48f, 24f * scale), center);
            }
            curY += 32f * scale;

            if (_testMode)
            {
                float badgeW = 130f * scale;
                float badgeH = 22f * scale;
                RectangleF badgeRect = new RectangleF((w - badgeW) / 2f, curY, badgeW, badgeH);
                using (GraphicsPath bp = IconGenerator.RoundedRect(badgeRect, 11f * scale))
                using (SolidBrush bb = new SolidBrush(TestBadgeBg))
                using (SolidBrush tb = new SolidBrush(TestBadgeText))
                using (Font bf = new Font("Segoe UI", 8.5f * scale, FontStyle.Bold))
                {
                    g.FillPath(bb, bp);
                    g.DrawString("TEST MODE", bf, tb, badgeRect, center);
                }
                curY += 28f * scale;
            }

            // Headline
            using (Font titleFont = new Font("Segoe UI", 28f * scale, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(TextPrimary))
            {
                RectangleF titleRect = new RectangleF(cardX + 28f, curY, cardW - 56f, 48f * scale);
                g.DrawString(_config.BreakTitle, titleFont, titleBrush, titleRect, center);
            }
            curY += 54f * scale;

            // Message
            using (Font msgFont = new Font("Segoe UI", 12.5f * scale, FontStyle.Regular))
            using (SolidBrush msgBrush = new SolidBrush(TextMuted))
            {
                RectangleF msgRect = new RectangleF(cardX + 44f, curY, cardW - 88f, 46f * scale);
                g.DrawString(_config.BreakMessage, msgFont, msgBrush, msgRect, center);
            }
            curY += 62f * scale;

            // Circular progress ring (centered vertically between message and footer)
            float availableTop = curY;
            float availableBottom = cardRect.Bottom - 54f * scale;
            float availableH = Math.Max(120f, availableBottom - availableTop);
            float ringSize = Math.Min(196f * scale, availableH - 16f * scale);
            float ringX = (w - ringSize) / 2f;
            float ringY = availableTop + (availableH - ringSize) / 2f;
            RectangleF ringRect = new RectangleF(ringX, ringY, ringSize, ringSize);
            float thickness = Math.Max(6f, 10f * scale);

            using (Pen trackPen = new Pen(RingTrack, thickness))
            {
                g.DrawEllipse(trackPen, ringRect);
            }

            if (progress > 0.001f)
            {
                using (Pen accentPen = new Pen(RingAccent, thickness))
                {
                    accentPen.StartCap = LineCap.Round;
                    accentPen.EndCap = LineCap.Round;
                    g.DrawArc(accentPen, ringRect, -90f, progress * 360f);
                }
            }

            using (Font timerFont = new Font("Segoe UI", Math.Max(22f, ringSize * 0.22f), FontStyle.Bold))
            using (SolidBrush timerBrush = new SolidBrush(TextPrimary))
            {
                g.DrawString(countdownText, timerFont, timerBrush, ringRect, center);
            }

            // Footer
            using (Font footerFont = new Font("Segoe UI", 10f * scale, FontStyle.Regular))
            using (SolidBrush footerBrush = new SolidBrush(TextMuted))
            {
                RectangleF footerRect = new RectangleF(cardX + 24f, cardRect.Bottom - 44f * scale, cardW - 48f, 26f * scale);
                g.DrawString("Your screen will restore automatically when time is up.", footerFont, footerBrush, footerRect, center);
            }

            center.Dispose();
        }

        private void DrawSecondaryOverlay(Graphics g, float w, float h, float scale, string countdownText, float progress)
        {
            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            center.LineAlignment = StringAlignment.Center;

            float cy = h / 2f;

            using (Font orgFont = new Font("Segoe UI", 11f * scale, FontStyle.Bold))
            using (SolidBrush accentBrush = new SolidBrush(RingAccent))
            {
                string org = (_config.OrgName ?? "Vidyasagar Academy").ToUpperInvariant();
                if (_testMode) org += "  •  TEST MODE";
                g.DrawString(org, orgFont, accentBrush, new RectangleF(24f, cy - 110f * scale, w - 48f, 24f * scale), center);
            }

            using (Font titleFont = new Font("Segoe UI", 22f * scale, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(TextPrimary))
            {
                g.DrawString(_config.BreakTitle, titleFont, titleBrush, new RectangleF(24f, cy - 72f * scale, w - 48f, 40f * scale), center);
            }

            using (Font timerFont = new Font("Segoe UI", 42f * scale, FontStyle.Bold))
            using (SolidBrush timerBrush = new SolidBrush(RingAccent))
            {
                g.DrawString(countdownText, timerFont, timerBrush, new RectangleF(24f, cy - 18f * scale, w - 48f, 68f * scale), center);
            }

            // Thin horizontal bar
            float barW = Math.Min(320f * scale, w * 0.5f);
            float barH = Math.Max(4f, 6f * scale);
            RectangleF track = new RectangleF((w - barW) / 2f, cy + 62f * scale, barW, barH);
            using (GraphicsPath tp = IconGenerator.RoundedRect(track, barH / 2f))
            using (SolidBrush tb = new SolidBrush(RingTrack))
            {
                g.FillPath(tb, tp);
            }
            if (progress > 0.01f)
            {
                RectangleF fill = new RectangleF(track.X, track.Y, Math.Max(barH, barW * progress), barH);
                using (GraphicsPath fp = IconGenerator.RoundedRect(fill, barH / 2f))
                using (SolidBrush fb = new SolidBrush(RingAccent))
                {
                    g.FillPath(fb, fp);
                }
            }

            center.Dispose();
        }
    }
}
