using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>扁平圆角按钮：普通 / 主要 / 开关 / 幽灵 样式，支持主题与悬停按压效果。</summary>
    public sealed class FlatButton : Control
    {
        public enum ButtonStyle { Normal, Primary, Ghost }
        private bool _hover, _pressed, _toggled, _isToggle;
        private ButtonStyle _style = ButtonStyle.Normal;

        public event Action Clicked;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            TabStop = false;
            Cursor = Cursors.Hand;
            Font = UiFonts.Get(9f);
            Height = Ui.Px(26);
        }

        public ButtonStyle Style
        {
            get { return _style; }
            set { _style = value; Invalidate(); }
        }

        public bool IsToggle
        {
            get { return _isToggle; }
            set { _isToggle = value; Invalidate(); }
        }

        public bool Toggled
        {
            get { return _toggled; }
            set { if (_toggled != value) { _toggled = value; Invalidate(); } }
        }

        public void ApplyTheme() { Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.PanelBg);
            Color bg, fg, border;
            bool accent = _style == ButtonStyle.Primary || (_isToggle && _toggled);
            if (!Enabled)
            {
                bg = _style == ButtonStyle.Ghost ? Color.Transparent : p.PanelBg;
                fg = p.TextMuted;
                border = p.Border;
            }
            else if (accent)
            {
                bg = _pressed ? p.AccentHover : (_hover ? p.AccentHover : p.Accent);
                fg = p.AccentText;
                border = bg;
                if (_isToggle && _toggled && !_pressed)
                {
                    bg = p.AccentSoft; fg = p.Accent; border = p.Accent;
                }
            }
            else if (_style == ButtonStyle.Ghost)
            {
                bg = _pressed ? p.ToolbarPressed : (_hover ? p.ToolbarHover : Color.Transparent);
                fg = p.TextSecondary;
                border = Color.Transparent;
            }
            else
            {
                bg = _pressed ? p.ButtonPressed : (_hover ? p.ButtonHover : p.ButtonBg);
                fg = p.TextPrimary;
                border = _hover ? p.Accent : p.ButtonBorder;
            }
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (bg.A > 0) Gfx.FillRound(g, r, Ui.Px(5), bg);
            if (border.A > 0) Gfx.DrawRound(g, r, Ui.Px(5), border, Math.Max(1f, Ui.Pxf(1f)));
            Rectangle tr = new Rectangle(Ui.Px(4), 0, Width - Ui.Px(8), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, tr, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Enabled) { _pressed = true; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            bool fire = _pressed && Enabled && ClientRectangle.Contains(e.Location);
            _pressed = false; Invalidate();
            if (fire)
            {
                var h = Clicked; if (h != null) h();
            }
        }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); Invalidate(); }
    }
}
