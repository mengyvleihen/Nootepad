using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Nootepad
{
    public sealed class ToolBarItem
    {
        public string Id;
        public ToolIcon Icon;
        public string Tooltip;
        public bool Separator;
        public bool Enabled = true;
        public bool Toggled;
    }

    /// <summary>自绘工具栏：矢量图标、悬停/按下/开关状态、宽度不足时自动收入“更多”菜单。</summary>
    public sealed class TopToolBar : Control
    {
        private readonly List<ToolBarItem> _items = new List<ToolBarItem>();
        private readonly List<int> _visible = new List<int>();
        private readonly List<Rectangle> _visibleRects = new List<Rectangle>();
        private readonly ToolTip _tip = new ToolTip();
        private int _hoverItem = -1;
        private int _pressedItem = -1;
        private int _hoverOverflow = -1;
        private bool _overflow;
        private Rectangle _overflowRect;
        private string _tipText = "";

        public event Action<string> ItemClicked;

        public TopToolBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Height = Ui.Px(38);
            _tip.InitialDelay = 450;
            _tip.ReshowDelay = 150;
            _tip.AutoPopDelay = 6000;
        }

        public void Add(string id, ToolIcon icon, string tooltip)
        {
            _items.Add(new ToolBarItem { Id = id, Icon = icon, Tooltip = tooltip });
        }

        public void AddSeparator()
        {
            _items.Add(new ToolBarItem { Separator = true });
        }

        public void SetState(string id, bool enabled, bool toggled = false)
        {
            bool changed = false;
            foreach (var it in _items)
            {
                if (it.Id == id && !it.Separator)
                {
                    if (it.Enabled != enabled || it.Toggled != toggled) { it.Enabled = enabled; it.Toggled = toggled; changed = true; }
                }
            }
            if (changed) Invalidate();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Current.ToolBarBg;
            Invalidate();
        }

        private void ComputeLayout()
        {
            _visible.Clear(); _visibleRects.Clear();
            int w = ClientSize.Width;
            int btn = Ui.Px(30), gap = Ui.Px(2), sepW = Ui.Px(11), pad = Ui.Px(6);
            int x = pad;
            int limit = w - Ui.Px(4);
            // 先判断是否会溢出
            int needed = pad;
            foreach (var it in _items) needed += it.Separator ? sepW : btn + gap;
            needed += pad;
            _overflow = needed > w;
            if (_overflow) limit = w - Ui.Px(30);
            int y = (ClientSize.Height - btn) / 2;
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                int width = it.Separator ? sepW : btn;
                if (x + width > limit) { _overflow = true; break; }
                _visible.Add(i);
                _visibleRects.Add(it.Separator ? Rectangle.Empty : new Rectangle(x, y, btn, btn));
                x += it.Separator ? sepW : btn + gap;
            }
            _overflowRect = _overflow ? new Rectangle(w - Ui.Px(30), y, btn, btn) : Rectangle.Empty;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.ToolBarBg);
            ComputeLayout();
            for (int k = 0; k < _visible.Count; k++)
            {
                var it = _items[_visible[k]];
                if (it.Separator)
                {
                    int x = _visibleRects[k].IsEmpty ? 0 : 0;
                    // 分隔线位置取下一个按钮左侧，或上一个按钮右侧
                    int sx;
                    if (k + 1 < _visibleRects.Count && !_visibleRects[k + 1].IsEmpty) sx = _visibleRects[k + 1].Left - Ui.Px(6);
                    else if (k > 0 && !_visibleRects[k - 1].IsEmpty) sx = _visibleRects[k - 1].Right + Ui.Px(5);
                    else sx = Ui.Px(10);
                    using (var pen = new Pen(p.ToolBarBorder))
                        g.DrawLine(pen, sx, Ui.Px(9), sx, Height - Ui.Px(9));
                    continue;
                }
                Rectangle r = _visibleRects[k];
                bool hov = _hoverItem == _visible[k];
                bool prs = _pressedItem == _visible[k];
                if (it.Toggled || prs || hov)
                {
                    Color bg = prs ? p.ToolbarPressed : (it.Toggled ? p.ToolbarToggleBg : p.ToolbarHover);
                    if (!it.Enabled) bg = p.ToolBarBg;
                    Gfx.FillRound(g, r, Ui.Px(5), bg);
                }
                Color ic = !it.Enabled ? p.ToolbarIconDisabled : (it.Toggled ? p.Accent : p.ToolbarIcon);
                int isz = Ui.Px(18);
                var ir = new Rectangle(r.X + (r.Width - isz) / 2, r.Y + (r.Height - isz) / 2, isz, isz);
                IconPainter.Draw(g, it.Icon, ir, ic);
            }
            if (_overflow)
            {
                if (_hoverOverflow == 1) Gfx.FillRound(g, _overflowRect, Ui.Px(5), p.ToolbarHover);
                using (var pen = new Pen(p.ToolbarIcon, Ui.Pxf(1.6f)))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                    float cx = _overflowRect.X + _overflowRect.Width / 2f, cy = _overflowRect.Y + _overflowRect.Height / 2f;
                    float o = Ui.Pxf(2.6f);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx - o, cy - Ui.Pxf(3.6f)), new PointF(cx + o, cy), new PointF(cx - o, cy + Ui.Pxf(3.6f))
                    });
                }
            }
            using (var pen = new Pen(p.ToolBarBorder))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }

        private int HitItem(Point pt)
        {
            for (int k = 0; k < _visible.Count; k++)
            {
                int idx = _visible[k];
                if (!_items[idx].Separator && _visibleRects[k].Contains(pt)) return idx;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_overflow && _overflowRect.Contains(e.Location))
            {
                if (_hoverOverflow != 1) { _hoverOverflow = 1; SetTip("更多工具"); Invalidate(); }
                return;
            }
            if (_hoverOverflow != -1) { _hoverOverflow = -1; Invalidate(); }
            int hit = HitItem(e.Location);
            if (hit != _hoverItem)
            {
                _hoverItem = hit;
                if (hit >= 0) SetTip(_items[hit].Tooltip + (string.IsNullOrEmpty(_items[hit].Tooltip) ? "" : ""));
                Invalidate();
            }
            if (_pressedItem >= 0 && _pressedItem != hit) { _pressedItem = -1; Invalidate(); }
        }

        private void SetTip(string text)
        {
            if (text == _tipText) return;
            _tipText = text;
            _tip.SetToolTip(this, text);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverItem != -1 || _hoverOverflow != -1 || _pressedItem != -1)
            {
                _hoverItem = -1; _hoverOverflow = -1; _pressedItem = -1; Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_overflow && _overflowRect.Contains(e.Location)) { ShowOverflowMenu(); return; }
            int hit = HitItem(e.Location);
            if (hit >= 0 && _items[hit].Enabled)
            {
                _pressedItem = hit;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int was = _pressedItem;
            _pressedItem = -1;
            if (was >= 0)
            {
                int hit = HitItem(e.Location);
                Invalidate();
                if (hit == was && _items[was].Enabled)
                {
                    var handler = ItemClicked;
                    if (handler != null) handler(_items[was].Id);
                }
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
        }

        private void ShowOverflowMenu()
        {
            var p = Theme.Current;
            var menu = new ContextMenuStrip
            {
                Renderer = new ThemeMenuRenderer(),
                BackColor = p.MenuBg,
                ForeColor = p.TextPrimary,
                ShowImageMargin = false,
                Font = UiFonts.Get(9f)
            };
            for (int k = 0; k < _items.Count; k++)
            {
                bool shown = false;
                for (int v = 0; v < _visible.Count; v++) if (_visible[v] == k) { shown = true; break; }
                if (shown || _items[k].Separator) continue;
                var it = _items[k];
                var mi = new ToolStripMenuItem(it.Tooltip) { Enabled = it.Enabled, ForeColor = it.Enabled ? p.TextPrimary : p.TextMuted };
                string id = it.Id;
                mi.Click += (s, a) => { var h = ItemClicked; if (h != null) h(id); };
                menu.Items.Add(mi);
            }
            menu.Closed += (s, a) => BeginInvoke((Action)(() => menu.Dispose()));
            menu.Show(this, new Point(Math.Max(0, _overflowRect.Left - Ui.Px(140)), Height));
        }
    }
}
