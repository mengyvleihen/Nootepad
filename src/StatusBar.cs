using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>底部状态栏：光标位置、字符统计、编码、换行符以及差异图例/汇总。</summary>
    public sealed class StatusBar : Control
    {
        private readonly ToolTip _tip = new ToolTip();
        public string CaretText = "";
        public string StatsText = "";
        public string EncodingText = "";
        public string NewlineText = "";
        public string Message = "";
        public bool HasDocument;
        public bool CompareMode;
        public bool DiffPending;
        public bool DiffIdentical;
        public int DiffLeft, DiffRight, DiffModified, DiffHunks;
        public bool DiffValid;

        public StatusBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Height = Ui.Px(28);
            Font = UiFonts.Get(8.5f);
            _tip.SetToolTip(this, "颜色图例：绿色 = 仅左侧有；粉色 = 仅右侧有；黄色 = 两侧都有但内容不同");
        }

        public void ApplyTheme() { Invalidate(); }

        private int DrawSep(Graphics g, int x, int y, int h)
        {
            using (var pen = new Pen(Theme.Current.StatusSeparator)) g.DrawLine(pen, x, y, x, y + h);
            return x + Ui.Px(10);
        }

        private static int Measure(Graphics g, string s, Font f)
        {
            return TextRenderer.MeasureText(g, s, f, new Size(10000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        }

        private static void DrawText(Graphics g, string s, Font f, int x, int y, int w, int h, Color c, TextFormatFlags align = TextFormatFlags.Left)
        {
            var r = new Rectangle(x, y, w, h);
            TextRenderer.DrawText(g, s, f, r, c, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | align);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.StatusBg);
            using (var pen = new Pen(p.Border)) g.DrawLine(pen, 0, 0, Width, 0);
            int H = Height;
            int innerH = H - 1;
            using (var pen = new Pen(p.StatusSeparator)) g.DrawLine(pen, 0, 0, Width, 0);
            var body = UiFonts.Get(8.5f);
            var strong = UiFonts.Get(8.5f, FontStyle.Bold);
            int x = Ui.Px(12);
            int rightLimit = Width - Ui.Px(10);

            // ---- 右侧：消息 + 差异汇总 ----
            int msgW = string.IsNullOrEmpty(Message) ? 0 : Measure(g, Message, body);
            int diffW = 0;
            int dot = Ui.Px(7), dotGap = Ui.Px(4), itemGap = Ui.Px(11);
            string sLeft = null, sRight = null, sMod = null, sTotal = null;
            int wLeft = 0, wRight = 0, wMod = 0, wTotal = 0;
            bool showSummary = CompareMode && DiffValid && !DiffPending;
            if (showSummary)
            {
                if (DiffIdentical)
                {
                    sTotal = "两份文件内容一致";
                    wTotal = Measure(g, sTotal, body);
                    diffW = Ui.Px(14) + wTotal;
                }
                else
                {
                    sLeft = "仅左 " + DiffLeft + " 行";
                    sRight = "仅右 " + DiffRight + " 行";
                    sMod = "修改 " + DiffModified + " 行";
                    sTotal = "共 " + DiffHunks + " 处差异";
                    wLeft = dot + dotGap + Measure(g, sLeft, body);
                    wRight = dot + dotGap + Measure(g, sRight, body);
                    wMod = dot + dotGap + Measure(g, sMod, body);
                    wTotal = Measure(g, sTotal, strong);
                    diffW = wLeft + itemGap + wRight + itemGap + wMod + Ui.Px(12) + wTotal;
                }
            }
            else if (CompareMode && DiffPending)
            {
                sTotal = "正在对比…";
                wTotal = Measure(g, sTotal, body);
                diffW = wTotal;
            }
            else if (CompareMode)
            {
                sTotal = "等待对比";
                wTotal = Measure(g, sTotal, body);
                diffW = wTotal;
            }

            int msgX = 0;
            if (msgW > 0)
            {
                // 消息放在最右侧；空间不足时让位给差异汇总
                int maxMsgW = Math.Max(0, rightLimit - x - 260 - (diffW > 0 ? diffW + Ui.Px(22) : 0));
                if (msgW > maxMsgW)
                {
                    string trimmed = Gfx.Ellipsize(g, Message, body, maxMsgW);
                    msgW = string.IsNullOrEmpty(trimmed) ? 0 : Measure(g, trimmed, body);
                    MessageShownCache = trimmed;
                }
                else MessageShownCache = Message;
                if (msgW > 0)
                {
                    msgX = rightLimit - msgW;
                    DrawText(g, MessageShownCache, body, msgX, 0, msgW, innerH, p.TextSecondary, TextFormatFlags.Right);
                    rightLimit = msgX - Ui.Px(16);
                }
            }
            if (diffW > 0 && rightLimit - diffW > x + Ui.Px(120))
            {
                int dx = rightLimit - diffW;
                if (showSummary && !DiffIdentical)
                {
                    int cx = dx;
                    DrawDot(g, cx, innerH, dot, p.OverviewOnlyLeft); cx += dot + dotGap;
                    DrawText(g, sLeft, body, cx, 0, Measure(g, sLeft, body), innerH, p.StatusFg); cx += Measure(g, sLeft, body) + itemGap;
                    DrawDot(g, cx, innerH, dot, p.OverviewOnlyRight); cx += dot + dotGap;
                    DrawText(g, sRight, body, cx, 0, Measure(g, sRight, body), innerH, p.StatusFg); cx += Measure(g, sRight, body) + itemGap;
                    DrawDot(g, cx, innerH, dot, p.OverviewModified); cx += dot + dotGap;
                    DrawText(g, sMod, body, cx, 0, Measure(g, sMod, body), innerH, p.StatusFg); cx += Measure(g, sMod, body) + Ui.Px(10);
                    using (var pen = new Pen(p.StatusSeparator)) g.DrawLine(pen, cx, Ui.Px(7), cx, innerH - Ui.Px(6));
                    cx += Ui.Px(10);
                    DrawText(g, sTotal, strong, cx, 0, Measure(g, sTotal, strong), innerH, p.StatusStrong);
                }
                else if (showSummary && DiffIdentical)
                {
                    int cx = dx;
                    DrawCheck(g, cx, innerH, Ui.Px(13), p.OverviewOnlyLeft);
                    cx += Ui.Px(16);
                    DrawText(g, sTotal, body, cx, 0, wTotal, innerH, p.StatusStrong);
                }
                else
                {
                    DrawText(g, sTotal, body, dx, 0, wTotal, innerH, p.TextSecondary);
                }
                rightLimit = dx - Ui.Px(16);
            }

            // ---- 左侧：光标/统计/编码/换行 ----
            if (HasDocument)
            {
                string[] parts = { CaretText, StatsText, EncodingText, NewlineText };
                for (int i = 0; i < parts.Length; i++)
                {
                    string s = parts[i] ?? "";
                    if (s.Length == 0) continue;
                    int w = Measure(g, s, body);
                    if (x + w > rightLimit - Ui.Px(12)) break;
                    DrawText(g, s, i == 0 ? strong : body, x, 0, w, innerH, i == 0 ? p.StatusStrong : p.StatusFg);
                    x += w;
                    if (i < parts.Length - 1 && x + Ui.Px(20) < rightLimit) x = DrawSep(g, x + Ui.Px(10), Ui.Px(7), innerH - Ui.Px(12));
                }
            }
        }

        private string MessageShownCache = "";

        private void DrawDot(Graphics g, int x, int height, int size, Color c)
        {
            using (var b = new SolidBrush(c))
                g.FillEllipse(b, x, (height - size) / 2f, size, size);
        }

        private void DrawCheck(Graphics g, int x, int height, int size, Color c)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var pen = new Pen(c, Math.Max(1.8f, Ui.Pxf(1.9f))))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                float ax = x + size * 0.12f, ay = height * 0.52f;
                g.DrawLines(pen, new[]
                {
                    new PointF(ax, ay),
                    new PointF(x + size * 0.42f, ay + size * 0.30f),
                    new PointF(x + size * 0.92f, ay - size * 0.34f)
                });
            }
            g.SmoothingMode = old;
        }
    }
}
