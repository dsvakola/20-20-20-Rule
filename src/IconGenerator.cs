using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace VidyasagarEyeCare
{
    internal static class IconGenerator
    {
        public static Icon CreateTrayIcon(bool paused)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color bg = paused ? Color.FromArgb(90, 98, 108) : Color.FromArgb(20, 52, 61);
                Color accent = paused ? Color.FromArgb(230, 190, 110) : Color.FromArgb(94, 196, 182);

                using (SolidBrush bgBrush = new SolidBrush(bg))
                using (Pen borderPen = new Pen(accent, 1.8f))
                using (GraphicsPath bgPath = RoundedRect(new RectangleF(1, 1, 30, 30), 7f))
                {
                    g.FillPath(bgBrush, bgPath);
                    g.DrawPath(borderPen, bgPath);
                }

                // Simple crisp eye glyph
                using (GraphicsPath eyePath = new GraphicsPath())
                {
                    eyePath.AddBezier(5, 16, 11, 8, 21, 8, 27, 16);
                    eyePath.AddBezier(27, 16, 21, 24, 11, 24, 5, 16);
                    eyePath.CloseFigure();

                    using (Pen eyePen = new Pen(Color.FromArgb(232, 243, 241), 2.1f))
                    {
                        g.DrawPath(eyePen, eyePath);
                    }
                }

                using (SolidBrush irisBrush = new SolidBrush(accent))
                {
                    g.FillEllipse(irisBrush, 12, 12, 8, 8);
                }
                using (SolidBrush pupilBrush = new SolidBrush(bg))
                {
                    g.FillEllipse(pupilBrush, 14.5f, 14.5f, 3, 3);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
