using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Nootepad
{
    public sealed class TabInfo
    {
        public string Title;
        public string Tooltip;
        public bool IsCompare;
        public bool IsModified;
    }

    /// <summary>自绘文档标签栏：支持关闭、中键关闭、滚轮横向滚动、新建标签按钮。</summary>
    public sealed class TabStrip : Control
    {
        private readonly List<TabInfo> _tabs = new List<TabInfo>();
        private readonly List<Rectangle> _tabRects = new List<Rectangle>();
        private readonly List<Rectangle> _closeRects = new List<Rectangle>();
        private readonly List<Rectangle> _iconRects = new List<Rectangle>();
        private readonly ToolTip _tip = new ToolTip();
        private int _active = -1;
        private int _hover = -1;
        private bool _hoverClose;
        private bool _hoverPlus;
        private int _scrollX;
        private Rectangle _plusRect;
        private string _tipText = "";

        public event Action<int> TabSelected;
        public event Action<int> TabCloseRequested;
        public event Action NewTabRequested;

        public TabStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Height = Ui.Px(34);
            _tip.InitialDelay = 500;
            _tip.AutoPopDelay = 8000;
        }

        public int ActiveIndex { get { return _active; } }

        public void ApplyTheme()
        {
            BackColor = Theme.Current.TabBarBg;
            Invalidate();
        }

        public void SetTabs(List<TabInfo> tabs, int active)
        {
            _tabs.Clear();
            if (tabs != null) _tabs.AddRange(tabs);
            _active = active;
            RecalcWidths();
            EnsureActiveVisible();
            Invalidate();
        }

        private int _tabW = 160;
        private int _gap = 2;

        private void RecalcWidths()
        {
            _gap = Ui.Px(2);
            int total = Ui.Px(6);
            // 动态决定标签宽度：可用空间足够则按内容，紧张时收缩到最小宽度
            int avail = ClientSize.Width - Ui.Px(40);
            int n = Math.Max(1, _tabs.Count);
            using (var g = CreateGraphics())
            {
                int minW = Ui.Px(104), maxW = Ui.Px(300);
                int idealSum = 0;
                var ideals = new List<int>();
                foreach (var t in _tabs)
                {
                    int tw = TextRenderer.MeasureText(g, t.Title ?? "", UiFonts.Get(9f), new Size(10000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                    int iw = Math.Max(minW, Math.Min(maxW, tw + Ui.Px(58)));
                    ideals.Add(iw);
                    idealSum += iw + _gap;
                }
                if (_tabs.Count > 0 && idealSum + Ui.Px(10) > avail)
                {
                    // 均匀收缩，但不低于最小宽度
                    int per = Math.Max(minW, (avail - _gap * _tabs.Count) / _tabs.Count);
                    _tabW = per;
                }
                else
                {
                    _tabW = -1; // 使用各自理想宽度
                }
                _ideals = ideals;
            }
        }

        private List<int> _ideals = new List<int>();

        private void BuildRects()
        {
            _tabRects.Clear(); _closeRects.Clear(); _iconRects.Clear();
            int x = Ui.Px(6);
            for (int i = 0; i < _tabs.Count; i++)
            {
                int w = _tabW > 0 ? _tabW : (i < _ideals.Count ? _ideals[i] : Ui.Px(160));
                var r = new Rectangle(x, Ui.Px(4), w, Height - Ui.Px(4));
                int cs = Ui.Px(18);
                var cr = new Rectangle(r.Right - Ui.Px(8) - cs, r.Y + (r.Height - cs) / 2, cs, cs);
                var ir = new Rectangle(r.X + Ui.Px(10), r.Y + (r.Height - Ui.Px(14)) / 2, Ui.Px(14), Ui.Px(14));
                _tabRects.Add(r); _closeRects.Add(cr); _iconRects.Add(ir);
                x += w + _gap;
            }
            int plus = Ui.Px(24);
            _plusRect = new Rectangle(x + Ui.Px(2), (Height - plus) / 2, plus, plus - Ui.Px(2));
        }

        private void EnsureActiveVisible()
        {
            BuildRects();
            if (_active < 0 || _active >= _tabRects.Count) { _scrollX = 0; return; }
            var r = _tabRects[_active];
            int viewW = ClientSize.Width - Ui.Px(12);
            if (r.Left - _scrollX < 0) _scrollX = r.Left - Ui.Px(6);
            else if (r.Right - _scrollX > viewW) _scrollX = r.Right - viewW + Ui.Px(4);
            int maxScroll = Math.Max(0, _plusRect.Right + Ui.Px(6));
            if (_scrollX > maxScroll) _scrollX = maxScroll;
            if (_scrollX < 0) _scrollX = 0;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RecalcWidths();
            EnsureActiveVisible();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.TabBarBg);
            BuildRects();
            if (_active >= 0 && _active < _tabRects.Count)
            {
                var ar = _tabRects[_active];
                int min = Math.Max(0, ar.Left + ar.Width - (ClientSize.Width - Ui.Px(8)));
                if (_scrollX < min && min > 0) _scrollX = Math.Min(min, Math.Max(0, _plusRect.Right - ClientSize.Width + Ui.Px(8)));
                if (_scrollX < 0) _scrollX = 0;
            }
            using (var pen = new Pen(p.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            var state = g.Save();
            g.SetClip(new Rectangle(0, 0, Width, Height));
            g.TranslateTransform(-_scrollX, 0);
            for (int i = 0; i < _tabs.Count; i++)
            {
                var t = _tabs[i];
                var r = _tabRects[i];
                if (r.Right < _scrollX - 2 || r.Left > _scrollX + Width + 2) continue;
                bool act = i == _active;
                bool hov = i == _hover;
                Color bg = act ? p.TabActiveBg : (hov ? p.TabHoverBg : p.TabInactiveBg);
                Color fg = act ? p.TabText : p.TabTextInactive;
                using (var path = TopRounded(r, Ui.Px(7)))
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                if (act)
                {
                    using (var b = new SolidBrush(p.Accent))
                    {
                        using (var path = TopRounded(new Rectangle(r.X, r.Y, r.Width, Ui.Px(3)), Ui.Px(2)))
                            g.FillPath(b, path);
                    }
                }
                // 图标：单文档 / 对比（双页）
                DrawTabGlyph(g, _iconRects[i], act ? p.Accent : p.ToolbarIconDisabled, t.IsCompare);
                // 标题
                int textLeft = _iconRects[i].Right + Ui.Px(6);
                int textRight = _closeRects[i].Left - Ui.Px(3);
                string title = t.Title ?? "";
                string shown = Gfx.Ellipsize(g, title, UiFonts.Get(9f, act ? FontStyle.Bold : FontStyle.Regular), Math.Max(10, textRight - textLeft));
                var tr = new Rectangle(textLeft, r.Y, Math.Max(10, textRight - textLeft), r.Height);
                TextRenderer.DrawText(g, shown, UiFonts.Get(9f, act ? FontStyle.Bold : FontStyle.Regular), tr, fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

                // 关闭按钮 / 修改圆点
                var cr = _closeRects[i];
                bool showClose = act || hov;
                bool closeHover = hov && _hoverClose;
                if (closeHover)
                {
                    Gfx.FillRound(g, cr, Ui.Px(4), p.TabCloseHover);
                    using (var pen = new Pen(Color.White, Ui.Pxf(1.6f)))
                    {
                        int m = Ui.Px(5);
                        g.DrawLine(pen, cr.Left + m, cr.Top + m, cr.Right - m, cr.Bottom - m);
                        g.DrawLine(pen, cr.Right - m, cr.Top + m, cr.Left + m, cr.Bottom - m);
                    }
                }
                else if (t.IsModified)
                {
                    int d = Ui.Px(7);
                    using (var b = new SolidBrush(act ? p.Accent : p.TextSecondary))
                        g.FillEllipse(b, cr.X + (cr.Width - d) / 2f, cr.Y + (cr.Height - d) / 2f, d, d);
                }
                else if (showClose)
                {
                    using (var pen = new Pen(act ? p.TextSecondary : p.TextMuted, Ui.Pxf(1.35f)))
                    {
                        int m = Ui.Px(5);
                        g.DrawLine(pen, cr.Left + m, cr.Top + m, cr.Right - m, cr.Bottom - m);
                        g.DrawLine(pen, cr.Right - m, cr.Top + m, cr.Left + m, cr.Bottom - m);
                    }
                }
            }
            // “+” 新建标签
            if (_hoverPlus) Gfx.FillRound(g, _plusRect, Ui.Px(5), p.ToolbarHover);
            using (var pen = new Pen(p.TextSecondary, Ui.Pxf(1.6f)))
            {
                int cx = _plusRect.X + _plusRect.Width / 2, cy = _plusRect.Y + _plusRect.Height / 2;
                int a = Ui.Px(5);
                g.DrawLine(pen, cx - a, cy, cx + a, cy);
                g.DrawLine(pen, cx, cy - a, cx, cy + a);
            }
            g.Restore(state);
            // 右侧边缘渐隐提示可滚动
            if (_scrollX > 0 || _plusRect.Right - _scrollX > Width - Ui.Px(8))
            {
                var r = new Rectangle(Width - Ui.Px(22), 0, Ui.Px(22), Height - 1);
                using (var br = new LinearGradientBrush(r, Color.FromArgb(0, p.TabBarBg), p.TabBarBg, 0f)) g.FillRectangle(br, r);
            }
        }

        private static GraphicsPath TopRounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
            path.CloseFigure();
            return path;
        }

        private static void DrawTabGlyph(Graphics g, Rectangle r, Color color, bool compare)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, 1.3f))
            {
                if (compare)
                {
                    float w = r.Width * 0.40f, h = r.Height * 0.86f;
                    float y = r.Y + (r.Height - h) / 2f;
                    g.DrawRectangle(pen, r.X + r.Width * 0.06f, y, w, h);
                    g.DrawRectangle(pen, r.X + r.Width * 0.54f, y, w, h);
                }
                else
                {
                    float w = r.Width * 0.68f, h = r.Height * 0.86f;
                    float x = r.X + (r.Width - w) / 2f, y = r.Y + (r.Height - h) / 2f;
                    g.DrawRectangle(pen, x, y, w, h);
                    g.DrawLine(pen, x + w * 0.25f, y + h * 0.34f, x + w * 0.75f, y + h * 0.34f);
                    g.DrawLine(pen, x + w * 0.25f, y + h * 0.62f, x + w * 0.75f, y + h * 0.62f);
                }
            }
            g.SmoothingMode = old;
        }

        private Point ContentPoint(Point pt) { return new Point(pt.X + _scrollX, pt.Y); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            BuildRects();
            Point cp = ContentPoint(e.Location);
            int newHover = -1; bool newClose = false; bool newPlus = _plusRect.Contains(cp);
            for (int i = 0; i < _tabRects.Count; i++)
            {
                if (_tabRects[i].Contains(cp)) { newHover = i; newClose = _closeRects[i].Contains(cp); break; }
            }
            if (newHover != _hover || newClose != _hoverClose || newPlus != _hoverPlus)
            {
                _hover = newHover; _hoverClose = newClose; _hoverPlus = newPlus;
                Cursor = (newClose || newPlus) ? Cursors.Hand : Cursors.Default;
                if (newHover >= 0)
                {
                    string tip = _tabs[newHover].Tooltip ?? _tabs[newHover].Title ?? "";
                    if (tip != _tipText) { _tipText = tip; _tip.SetToolTip(this, tip); }
                }
                else _tip.SetToolTip(this, "");
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1 || _hoverClose || _hoverPlus)
            {
                _hover = -1; _hoverClose = false; _hoverPlus = false; Cursor = Cursors.Default; Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            BuildRects();
            Point cp = ContentPoint(e.Location);
            if (e.Button == MouseButtons.Left && _plusRect.Contains(cp))
            {
                var h = NewTabRequested; if (h != null) h();
                return;
            }
            for (int i = 0; i < _tabRects.Count; i++)
            {
                if (!_tabRects[i].Contains(cp)) continue;
                if (e.Button == MouseButtons.Middle)
                {
                    var h = TabCloseRequested; if (h != null) h(i);
                    return;
                }
                if (e.Button == MouseButtons.Left)
                {
                    if (_closeRects[i].Contains(cp))
                    {
                        var h = TabCloseRequested; if (h != null) h(i);
                    }
                    else
                    {
                        var h = TabSelected; if (h != null) h(i);
                    }
                }
                return;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_tabs.Count == 0) return;
            int maxScroll = Math.Max(0, _plusRect.Right + Ui.Px(8) - ClientSize.Width);
            if (maxScroll <= 0) return;
            _scrollX -= Math.Sign(e.Delta) * Ui.Px(80);
            if (_scrollX < 0) _scrollX = 0;
            if (_scrollX > maxScroll) _scrollX = maxScroll;
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            BuildRects();
            Point cp = ContentPoint(e.Location);
            if (e.Button == MouseButtons.Left && cp.X > (_tabRects.Count > 0 ? _tabRects[_tabRects.Count - 1].Right : 0) && !_plusRect.Contains(cp))
            {
                var h = NewTabRequested; if (h != null) h();
            }
        }
    }
}
