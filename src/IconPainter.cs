using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Nootepad
{
    public enum ToolIcon
    {
        New, Open, OpenCompare, Save, SaveAll, Print,
        Undo, Redo, Cut, Copy, Paste,
        Find, Replace, PrevDiff, NextDiff, Swap,
        Wrap, SyncScroll, Font, Theme, Help, Close, IgnoreWhitespace, Info, Folder
    }

    public static class IconPainter
    {
        public static void Draw(Graphics g, ToolIcon icon, Rectangle bounds, Color color)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float s = Math.Min(bounds.Width, bounds.Height) / 16f;
            float ox = bounds.X + (bounds.Width - 16f * s) / 2f;
            float oy = bounds.Y + (bounds.Height - 16f * s) / 2f;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(s, s);
            using (var pen = new Pen(color, 1.45f))
            using (var brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                DrawCore(g, icon, pen, brush, color);
            }
            g.Restore(state);
        }

        private static void DrawCore(Graphics g, ToolIcon icon, Pen pen, SolidBrush brush, Color color)
        {
            switch (icon)
            {
                case ToolIcon.New:
                    g.DrawLines(pen, P(4.6f, 1.8f, 9.4f, 1.8f, 12.2f, 4.6f, 12.2f, 8.2f));
                    g.DrawLines(pen, P(4.6f, 1.8f, 2.4f, 1.8f, 2.4f, 14.2f, 8.6f, 14.2f));
                    g.DrawLines(pen, P(9.4f, 1.8f, 9.4f, 4.6f, 12.2f, 4.6f));
                    g.DrawLine(pen, 10.2f, 11.2f, 14.4f, 11.2f);
                    g.DrawLine(pen, 12.3f, 9.1f, 12.3f, 13.3f);
                    break;
                case ToolIcon.Open:
                    g.DrawLines(pen, P(1.8f, 4.2f, 6.1f, 4.2f, 7.6f, 5.9f, 13.2f, 5.9f, 14.2f, 13.4f, 1.8f, 13.4f, 1.8f, 4.2f));
                    g.DrawLine(pen, 2.4f, 7.6f, 14.6f, 7.6f);
                    break;
                case ToolIcon.OpenCompare:
                    g.DrawRectangle(pen, 1.8f, 2.6f, 5.2f, 10.8f);
                    g.DrawRectangle(pen, 9.0f, 2.6f, 5.2f, 10.8f);
                    g.DrawLine(pen, 3.3f, 5.4f, 5.5f, 5.4f);
                    g.DrawLine(pen, 3.3f, 7.8f, 5.5f, 7.8f);
                    g.DrawLine(pen, 10.5f, 5.4f, 12.7f, 5.4f);
                    g.DrawLine(pen, 10.5f, 7.8f, 12.7f, 7.8f);
                    g.DrawLine(pen, 8f, 11.2f, 8f, 13.6f);
                    break;
                case ToolIcon.Save:
                    g.DrawLines(pen, P(2.2f, 2.2f, 11.4f, 2.2f, 13.8f, 4.6f, 13.8f, 13.8f, 2.2f, 13.8f, 2.2f, 2.2f));
                    g.DrawRectangle(pen, 4.8f, 2.2f, 6.2f, 3.8f);
                    g.DrawRectangle(pen, 4.4f, 9.0f, 7.2f, 4.8f);
                    break;
                case ToolIcon.SaveAll:
                    g.DrawLines(pen, P(5.6f, 4.4f, 5.6f, 1.9f, 12.8f, 1.9f, 14.3f, 3.4f, 14.3f, 7.0f));
                    g.DrawLines(pen, P(2.0f, 5.6f, 10.8f, 5.6f, 12.8f, 7.6f, 12.8f, 14.1f, 2.0f, 14.1f, 2.0f, 5.6f));
                    g.DrawRectangle(pen, 4.3f, 5.6f, 5.4f, 3.2f);
                    g.DrawRectangle(pen, 4.0f, 10.2f, 6.2f, 3.9f);
                    break;
                case ToolIcon.Print:
                    g.DrawLines(pen, P(4.8f, 5.2f, 4.8f, 2.0f, 11.2f, 2.0f, 11.2f, 5.2f));
                    g.DrawLines(pen, P(3.0f, 5.4f, 13.0f, 5.4f, 14.2f, 6.6f, 14.2f, 11.0f, 11.4f, 11.0f));
                    g.DrawLines(pen, P(4.6f, 11.0f, 1.8f, 11.0f, 1.8f, 6.6f, 3.0f, 5.4f));
                    g.DrawRectangle(pen, 4.6f, 9.6f, 6.8f, 4.4f);
                    g.DrawLine(pen, 6.1f, 11.6f, 9.9f, 11.6f);
                    g.FillEllipse(brush, 11.1f, 7.2f, 1.3f, 1.3f);
                    break;
                case ToolIcon.Undo:
                    g.DrawBezier(pen, 3.6f, 6.8f, 6.2f, 2.8f, 11.8f, 3.4f, 13.3f, 8.0f);
                    g.DrawBezier(pen, 13.3f, 8.0f, 13.9f, 10.2f, 12.2f, 12.7f, 8.6f, 12.9f);
                    g.DrawLines(pen, P(3.7f, 2.5f, 3.7f, 6.8f, 8.0f, 6.8f));
                    break;
                case ToolIcon.Redo:
                    g.DrawBezier(pen, 12.4f, 6.8f, 9.8f, 2.8f, 4.2f, 3.4f, 2.7f, 8.0f);
                    g.DrawBezier(pen, 2.7f, 8.0f, 2.1f, 10.2f, 3.8f, 12.7f, 7.4f, 12.9f);
                    g.DrawLines(pen, P(12.3f, 2.5f, 12.3f, 6.8f, 8.0f, 6.8f));
                    break;
                case ToolIcon.Cut:
                    g.DrawEllipse(pen, 2.4f, 9.8f, 4.2f, 4.2f);
                    g.DrawEllipse(pen, 2.4f, 2.0f, 4.2f, 4.2f);
                    g.DrawLine(pen, 6.1f, 10.6f, 13.8f, 2.6f);
                    g.DrawLine(pen, 6.1f, 5.4f, 13.8f, 13.4f);
                    break;
                case ToolIcon.Copy:
                    g.DrawLines(pen, P(5.6f, 10.8f, 5.6f, 1.9f, 12.9f, 1.9f, 12.9f, 10.8f));
                    g.DrawLines(pen, P(2.6f, 5.0f, 2.6f, 14.1f, 9.9f, 14.1f, 9.9f, 5.0f, 2.6f, 5.0f));
                    break;
                case ToolIcon.Paste:
                    g.DrawLines(pen, P(5.4f, 3.2f, 3.0f, 3.2f, 3.0f, 14.2f, 13.0f, 14.2f, 13.0f, 3.2f, 10.6f, 3.2f));
                    g.DrawLines(pen, P(5.8f, 2.2f, 5.8f, 1.7f, 10.2f, 1.7f, 10.2f, 2.2f, 10.2f, 4.3f, 5.8f, 4.3f, 5.8f, 2.2f));
                    g.DrawLine(pen, 5.6f, 8.0f, 10.4f, 8.0f);
                    g.DrawLine(pen, 5.6f, 10.8f, 10.4f, 10.8f);
                    break;
                case ToolIcon.Find:
                    g.DrawEllipse(pen, 1.9f, 1.9f, 8.2f, 8.2f);
                    g.DrawLine(pen, 9.2f, 9.2f, 14.0f, 14.0f);
                    break;
                case ToolIcon.Replace:
                    g.DrawEllipse(pen, 1.8f, 3.4f, 7.2f, 7.2f);
                    g.DrawLine(pen, 8.1f, 9.7f, 12.0f, 13.6f);
                    g.DrawLine(pen, 10.4f, 2.4f, 14.4f, 2.4f);
                    g.DrawLines(pen, P(12.7f, 0.8f, 14.5f, 2.4f, 12.7f, 4.0f));
                    break;
                case ToolIcon.PrevDiff:
                    g.DrawPolygon(pen, P(8.0f, 3.2f, 13.2f, 10.3f, 2.8f, 10.3f));
                    g.DrawLine(pen, 3.2f, 13.4f, 12.8f, 13.4f);
                    break;
                case ToolIcon.NextDiff:
                    g.DrawPolygon(pen, P(8.0f, 12.8f, 13.2f, 5.7f, 2.8f, 5.7f));
                    g.DrawLine(pen, 3.2f, 2.6f, 12.8f, 2.6f);
                    break;
                case ToolIcon.Swap:
                    g.DrawLine(pen, 2.2f, 5.2f, 13.8f, 5.2f);
                    g.DrawLines(pen, P(10.8f, 2.4f, 13.8f, 5.2f, 10.8f, 8.0f));
                    g.DrawLine(pen, 13.8f, 10.8f, 2.2f, 10.8f);
                    g.DrawLines(pen, P(5.2f, 8.0f, 2.2f, 10.8f, 5.2f, 13.6f));
                    break;
                case ToolIcon.Wrap:
                    g.DrawLine(pen, 2.0f, 3.6f, 13.8f, 3.6f);
                    g.DrawLine(pen, 2.0f, 7.8f, 11.8f, 7.8f);
                    g.DrawBezier(pen, 11.8f, 7.8f, 14.2f, 7.8f, 14.2f, 11.6f, 11.8f, 11.6f);
                    g.DrawLine(pen, 11.8f, 11.6f, 6.2f, 11.6f);
                    g.DrawLines(pen, P(8.4f, 9.4f, 6.2f, 11.6f, 8.4f, 13.8f));
                    break;
                case ToolIcon.SyncScroll:
                    g.DrawLine(pen, 5.0f, 13.4f, 5.0f, 3.0f);
                    g.DrawLines(pen, P(2.4f, 5.5f, 5.0f, 2.7f, 7.6f, 5.5f));
                    g.DrawLine(pen, 11.0f, 2.6f, 11.0f, 13.0f);
                    g.DrawLines(pen, P(8.4f, 10.5f, 11.0f, 13.3f, 13.6f, 10.5f));
                    break;
                case ToolIcon.Font:
                    g.DrawLines(pen, P(3.4f, 13.4f, 7.8f, 2.8f, 8.2f, 2.8f, 12.6f, 13.4f));
                    g.DrawLine(pen, 5.3f, 9.7f, 10.7f, 9.7f);
                    break;
                case ToolIcon.Theme:
                    g.DrawEllipse(pen, 2.4f, 2.4f, 11.2f, 11.2f);
                    g.FillPie(brush, 2.4f, 2.4f, 11.2f, 11.2f, -90f, 180f);
                    break;
                case ToolIcon.Help:
                    g.DrawEllipse(pen, 2.2f, 2.2f, 11.6f, 11.6f);
                    g.DrawBezier(pen, 6.0f, 6.2f, 6.0f, 3.8f, 10.4f, 3.8f, 10.2f, 6.4f);
                    g.DrawBezier(pen, 10.2f, 6.4f, 10.0f, 8.4f, 8.0f, 8.0f, 8.0f, 10.2f);
                    g.FillEllipse(brush, 7.3f, 11.6f, 1.5f, 1.5f);
                    break;
                case ToolIcon.Close:
                    g.DrawLine(pen, 4.0f, 4.0f, 12.0f, 12.0f);
                    g.DrawLine(pen, 12.0f, 4.0f, 4.0f, 12.0f);
                    break;
                case ToolIcon.IgnoreWhitespace:
                    g.DrawLine(pen, 2.2f, 4.2f, 9.8f, 4.2f);
                    g.DrawLine(pen, 2.2f, 8.0f, 8.2f, 8.0f);
                    g.DrawLine(pen, 2.2f, 11.8f, 10.2f, 11.8f);
                    g.DrawLine(pen, 10.8f, 9.8f, 14.4f, 6.2f);
                    g.DrawLine(pen, 10.8f, 6.2f, 14.4f, 9.8f);
                    break;
                case ToolIcon.Info:
                    g.DrawEllipse(pen, 2.2f, 2.2f, 11.6f, 11.6f);
                    g.DrawLine(pen, 8.0f, 7.2f, 8.0f, 11.6f);
                    g.FillEllipse(brush, 7.2f, 4.2f, 1.6f, 1.6f);
                    break;
                case ToolIcon.Folder:
                    g.DrawLines(pen, P(1.8f, 4.2f, 6.1f, 4.2f, 7.6f, 5.9f, 14.2f, 5.9f, 14.2f, 13.2f, 1.8f, 13.2f, 1.8f, 4.2f));
                    break;
            }
        }

        private static PointF[] P(params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            return pts;
        }
    }
}
