using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>没有打开任何标签页时显示的欢迎页：快捷入口、拖放提示、最近文件与高亮图例。</summary>
    public sealed class WelcomeView : Control
    {
        private readonly List<string> _recent = new List<string>();
        private readonly List<Rectangle> _recentRects = new List<Rectangle>();
        private readonly List<string> _recentShown = new List<string>();
        private Rectangle _cardOpen, _cardCompare, _legendRect;
        private int _hover = -1; // 0 打开，1 对比，2+i 最近文件
        private readonly ToolTip _tip = new ToolTip();
        private readonly ContextMenuStrip _recentMenu;
        private string _menuPath;

        public event Action OpenFilesRequested;
        public event Action OpenCompareRequested;
        public event Action<string> RecentRequested;
        public event Action<string> RecentRemoveRequested;

        public WelcomeView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Current.WelcomeBg;
            TabStop = false;

            // 最近打开记录的右键菜单
            _recentMenu = new ContextMenuStrip { Font = UiFonts.Get(9.5f), ShowImageMargin = false };
            var miOpen = new ToolStripMenuItem("打开该文件");
            miOpen.Click += (s, e) => RaiseRecent(_menuPath);
            var miRemove = new ToolStripMenuItem("从“最近打开”中移除");
            miRemove.Click += (s, e) => { var h = RecentRemoveRequested; if (h != null && _menuPath != null) h(_menuPath); };
            _recentMenu.Items.Add(miOpen);
            _recentMenu.Items.Add(miRemove);
            _recentMenu.Closed += (s, e) => { _menuPath = null; _hover = -1; Invalidate(); };
            ApplyMenuTheme();
        }

        private void ApplyMenuTheme()
        {
            var p = Theme.Current;
            _recentMenu.BackColor = p.MenuBg;
            _recentMenu.ForeColor = p.TextPrimary;
            _recentMenu.Renderer = new ThemeMenuRenderer();
            foreach (ToolStripItem it in _recentMenu.Items) it.ForeColor = p.TextPrimary;
        }

        private void RaiseRecent(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            var ev = RecentRequested;
            if (ev != null) ev(path);
        }

        public void SetRecent(IList<string> recent)
        {
            _recent.Clear();
            if (recent != null)
            {
                for (int i = 0; i < recent.Count && i < 6; i++) _recent.Add(recent[i]);
            }
            Invalidate();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Current.WelcomeBg;
            ApplyMenuTheme();
            Invalidate();
        }

        private void BuildLayout(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int wc = Math.Min(Ui.Px(760), Math.Max(Ui.Px(460), W - Ui.Px(80)));
            int x = (W - wc) / 2;
            int gap = Ui.Px(16);
            int cardW = (wc - gap) / 2;
            int cardH = Ui.Px(92);
            _recentShown.Clear();
            _recentRects.Clear();

            int recentRows = Math.Min(_recent.Count, H < Ui.Px(690) ? 4 : 6);
            int logoH = Ui.Px(62);
            int heroH = logoH + Ui.Px(46) + Ui.Px(28); // 标志 + 标题 + 副标题（卡片在其下方）
            int y = Ui.Px(34);
            // 估算总高度以垂直居中
            int total = heroH + Ui.Px(26) + cardH + Ui.Px(20) + Ui.Px(18);
            if (recentRows > 0) total += Ui.Px(28) + Ui.Px(22) + recentRows * Ui.Px(34);
            total += Ui.Px(54);
            if (total < H) y = Math.Max(Ui.Px(20), (H - total) / 2 - Ui.Px(4));

            _heroTop = y;
            _cardOpen = new Rectangle(x, y + heroH + Ui.Px(24), cardW, cardH);
            _cardCompare = new Rectangle(_cardOpen.Right + gap, _cardOpen.Top, cardW, cardH);
            int cy = _cardOpen.Bottom + Ui.Px(18);
            _hintRect = new Rectangle(x, cy, wc, Ui.Px(20));
            cy += Ui.Px(26);
            if (recentRows > 0)
            {
                _recentHeaderY = cy;
                cy += Ui.Px(24);
                for (int i = 0; i < recentRows; i++)
                {
                    _recentRects.Add(new Rectangle(x, cy, wc, Ui.Px(32)));
                    _recentShown.Add(_recent[i]);
                    cy += Ui.Px(34);
                }
            }
            else _recentHeaderY = -1;
            _legendRect = new Rectangle(x, cy + Ui.Px(12), wc, Ui.Px(28));
            _contentLeft = x; _contentWidth = wc;
        }

        private int _heroTop, _recentHeaderY = -1, _contentLeft, _contentWidth;
        private Rectangle _hintRect;

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.WelcomeBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            BuildLayout(g);
            int W = ClientSize.Width;
            int cx = W / 2;

            // ---- 标志与标题 ----
            int logo = Ui.Px(62);
            DrawLogo(g, new Rectangle(cx - logo / 2, _heroTop, logo, logo));
            using (var f = new Font(UiFonts.UiFamily, 21f, FontStyle.Bold, GraphicsUnit.Point))
            using (var b = new SolidBrush(p.TextPrimary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawString(AppConfig.AppName, f, b, new RectangleF(0, _heroTop + logo + Ui.Px(2), W, Ui.Px(46)), sf);
            }
            var f10 = UiFonts.Get(10.5f); // 缓存字体，不能 using 释放
            using (var b = new SolidBrush(p.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawString("同时打开两份 TXT，自动对比并高亮每一处异同", f10, b, new RectangleF(0, _heroTop + logo + Ui.Px(48), W, Ui.Px(26)), sf);
            }

            // ---- 两个入口卡片 ----
            DrawActionCard(g, _cardOpen, 0, ToolIcon.Folder, "打开 TXT 文件", "单份直接编辑 · 多选两份自动对比", "Ctrl + O");
            DrawActionCard(g, _cardCompare, 1, ToolIcon.OpenCompare, "选择两份文件对比", "原稿与修订稿并排校对，差异一目了然", "Ctrl + Shift + O");

            // ---- 拖放提示 ----
            var fHint = UiFonts.Get(9f); // 缓存字体，不能 using 释放
            using (var b = new SolidBrush(p.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("也可以把 TXT 文件直接拖进窗口：拖入 1 个打开单窗，拖入 2 个自动开始对比", fHint, b, _hintRect, sf);
            }

            // ---- 最近打开 ----
            if (_recentHeaderY >= 0 && _recentShown.Count > 0)
            {
                var fRecent = UiFonts.Get(9f, FontStyle.Bold); // 缓存字体，不能 using 释放
                using (var b = new SolidBrush(p.TextSecondary))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center })
                    g.DrawString("最近打开", fRecent, b, new RectangleF(_contentLeft + Ui.Px(2), _recentHeaderY, _contentWidth, Ui.Px(20)), sf);
                for (int i = 0; i < _recentShown.Count; i++)
                {
                    var r = _recentRects[i];
                    bool hov = _hover == 2 + i;
                    if (hov)
                    {
                        Gfx.FillRound(g, r, Ui.Px(6), p.CardHover);
                        Gfx.DrawRound(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), Ui.Px(6), p.CardBorder);
                    }
                    string path = _recentShown[i];
                    string name = "";
                    try { name = Path.GetFileName(path); } catch { name = path; }
                    var ir = new Rectangle(r.X + Ui.Px(10), r.Y + (r.Height - Ui.Px(16)) / 2, Ui.Px(16), Ui.Px(16));
                    IconPainter.Draw(g, ToolIcon.New, ir, hov ? p.Accent : p.TextSecondary);
                    var nf = UiFonts.Get(9.5f);
                    int nameW = Math.Min(Ui.Px(210), TextRenderer.MeasureText(g, name, nf, new Size(10000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
                    var nr = new Rectangle(ir.Right + Ui.Px(8), r.Y, Math.Max(Ui.Px(40), nameW), r.Height);
                    TextRenderer.DrawText(g, Gfx.Ellipsize(g, name, nf, nr.Width), nf, nr, p.TextPrimary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    int px = nr.Right + Ui.Px(12);
                    int pw = r.Right - px - Ui.Px(12);
                    if (pw > 40)
                    {
                        TextRenderer.DrawText(g, Gfx.Ellipsize(g, path, UiFonts.Get(8.5f), pw), UiFonts.Get(8.5f), new Rectangle(px, r.Y, pw, r.Height), p.TextMuted,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PathEllipsis);
                    }
                }
            }

            // ---- 高亮图例 ----
            DrawLegend(g, _legendRect);
        }

        private void DrawActionCard(Graphics g, Rectangle r, int id, ToolIcon icon, string title, string desc, string key)
        {
            var p = Theme.Current;
            bool hov = _hover == id;
            var rr = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            // 轻微阴影
            Gfx.FillRound(g, new Rectangle(rr.X, rr.Y + Ui.Px(2), rr.Width, rr.Height), Ui.Px(10), Color.FromArgb(18, 30, 60, 120));
            Gfx.FillRound(g, rr, Ui.Px(10), hov ? p.CardHover : p.CardBg);
            Gfx.DrawRound(g, rr, Ui.Px(10), hov ? p.Accent : p.CardBorder, hov ? Math.Max(1.5f, Ui.Pxf(1.5f)) : 1f);

            int badge = Ui.Px(42);
            var br = new Rectangle(rr.X + Ui.Px(16), rr.Y + (rr.Height - badge) / 2, badge, badge);
            Gfx.FillRound(g, br, Ui.Px(9), hov ? p.Accent : p.AccentSoft);
            int isz = Ui.Px(22);
            IconPainter.Draw(g, icon, new Rectangle(br.X + (badge - isz) / 2, br.Y + (badge - isz) / 2, isz, isz), hov ? p.AccentText : p.Accent);

            int tx = br.Right + Ui.Px(13);
            int tw = rr.Right - tx - Ui.Px(10);
            var tf = UiFonts.Get(11.5f, FontStyle.Bold);
            TextRenderer.DrawText(g, title, tf, new Rectangle(tx, rr.Y + Ui.Px(15), tw, Ui.Px(24)), p.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            var df = UiFonts.Get(8.5f);
            TextRenderer.DrawText(g, desc, df, new Rectangle(tx, rr.Y + Ui.Px(40), tw, Ui.Px(20)), p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, key, UiFonts.Get(8f), new Rectangle(tx, rr.Y + Ui.Px(60), tw, Ui.Px(18)), p.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        private void DrawLegend(Graphics g, Rectangle r)
        {
            var p = Theme.Current;
            string[] labels = { "仅左侧有", "仅右侧有", "两侧内容不同", "逐字差异片段" };
            Color[] swatches = { p.DiffOnlyLeftBg, p.DiffOnlyRightBg, p.DiffModifiedBg, p.DiffModifiedFrag };
            Color[] borders = { p.OverviewOnlyLeft, p.OverviewOnlyRight, p.OverviewModified, p.OverviewModified };
            var f = UiFonts.Get(8.5f);
            string title = "差异高亮图例";
            int titleW = TextRenderer.MeasureText(g, title, f, new Size(10000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            int sw = Ui.Px(18), sh = Ui.Px(12), gapLabel = Ui.Px(5), gapItem = Ui.Px(18);
            int total = titleW + Ui.Px(14);
            int[] lblW = new int[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                lblW[i] = TextRenderer.MeasureText(g, labels[i], f, new Size(10000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                total += sw + gapLabel + lblW[i] + (i < labels.Length - 1 ? gapItem : 0);
            }
            int x = r.X + Math.Max(0, (r.Width - total) / 2);
            int cy = r.Y + r.Height / 2;
            TextRenderer.DrawText(g, title, f, new Rectangle(x, r.Y, titleW, r.Height), p.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            x += titleW + Ui.Px(14);
            for (int i = 0; i < labels.Length; i++)
            {
                Gfx.FillRound(g, new Rectangle(x, cy - sh / 2, sw, sh), Ui.Px(3), swatches[i]);
                Gfx.DrawRound(g, new Rectangle(x, cy - sh / 2, sw - 1, sh - 1), Ui.Px(3), borders[i]);
                x += sw + gapLabel;
                TextRenderer.DrawText(g, labels[i], f, new Rectangle(x, r.Y, lblW[i], r.Height), p.TextSecondary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                x += lblW[i] + gapItem;
            }
        }

        private static void DrawLogo(Graphics g, Rectangle r)
        {
            float s = r.Width;
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            var full = new Rectangle(r.X, r.Y, r.Width, r.Height);
            using (var path = Gfx.RoundRect(full, (int)(s * 0.22f)))
            using (var lg = new LinearGradientBrush(full, Color.FromArgb(59, 130, 246), Color.FromArgb(29, 78, 216), 55f))
                g.FillPath(lg, path);
            // 两页白纸
            float pw = s * 0.34f, ph = s * 0.60f, py = s * 0.20f, gap = s * 0.05f;
            float px1 = r.X + (s - (pw * 2 + gap)) / 2f, px2 = px1 + pw + gap;
            using (var b = new SolidBrush(Color.FromArgb(250, 252, 255)))
            {
                using (var p = Gfx.RoundRect(new Rectangle((int)px1, (int)(r.Y + py), (int)pw, (int)ph), (int)(s * 0.06f))) g.FillPath(b, p);
                using (var p = Gfx.RoundRect(new Rectangle((int)px2, (int)(r.Y + py), (int)pw, (int)ph), (int)(s * 0.06f))) g.FillPath(b, p);
            }
            // 页面上的彩色行
            Color lightLine = Color.FromArgb(203, 213, 225);
            Color green = Color.FromArgb(136, 214, 118);
            Color pink = Color.FromArgb(244, 166, 170);
            Color amber = Color.FromArgb(255, 196, 54);
            float lh = s * 0.038f, lx = s * 0.045f;
            float[] ys = { 0.275f, 0.335f, 0.405f, 0.465f, 0.535f, 0.595f, 0.665f };
            for (int i = 0; i < ys.Length; i++)
            {
                float w = i == 1 || i == 4 ? 0.25f : 0.20f;
                Color cl = i == 2 || i == 3 ? green : (i == 4 || i == 5 ? amber : lightLine);
                Color cr = i == 2 || i == 3 ? pink : (i == 4 || i == 5 ? amber : lightLine);
                using (var b = new SolidBrush(cl)) g.FillRectangle(b, px1 + lx, r.Y + ys[i] * s, w * s, lh);
                using (var b = new SolidBrush(cr)) g.FillRectangle(b, px2 + lx, r.Y + ys[i] * s, w * s, lh);
            }
            g.SmoothingMode = old;
        }

        private int HitTest(Point pt)
        {
            if (_cardOpen.Contains(pt)) return 0;
            if (_cardCompare.Contains(pt)) return 1;
            for (int i = 0; i < _recentRects.Count; i++) if (_recentRects[i].Contains(pt)) return 2 + i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != _hover)
            {
                _hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                if (h >= 2 && h - 2 < _recentShown.Count) _tip.SetToolTip(this, _recentShown[h - 2]);
                else if (h == 0) _tip.SetToolTip(this, "打开一个或多个 TXT 文件");
                else if (h == 1) _tip.SetToolTip(this, "同时选择两份 TXT 文件进行对比");
                else _tip.SetToolTip(this, "");
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Right) return;
            // 右键点在“最近打开”的某一条记录上：弹出菜单，可移除该记录
            using (var g = CreateGraphics()) BuildLayout(g);
            int h = HitTest(e.Location);
            if (h < 2 || h - 2 >= _recentShown.Count) return;
            _menuPath = _recentShown[h - 2];
            _hover = h;
            ApplyMenuTheme();
            Invalidate();
            _recentMenu.Show(this, e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int h = HitTest(e.Location);
            if (h == 0) { var ev = OpenFilesRequested; if (ev != null) ev(); }
            else if (h == 1) { var ev = OpenCompareRequested; if (ev != null) ev(); }
            else if (h >= 2 && h - 2 < _recentShown.Count) RaiseRecent(_recentShown[h - 2]);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

        /// <summary>仅用于截图自测：在第一条“最近打开”记录处弹出右键菜单。</summary>
        public void SimulateRecentContextMenu()
        {
            if (_recentShown.Count == 0) return;
            using (var g = CreateGraphics()) BuildLayout(g);
            if (_recentRects.Count == 0) return;
            var r = _recentRects[0];
            _menuPath = _recentShown[0];
            _hover = 2;
            ApplyMenuTheme();
            Invalidate();
            _recentMenu.Show(this, new Point(r.X + Ui.Px(120), r.Y + r.Height / 2));
        }
    }
}
