using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>主题调色板。</summary>
    public sealed class ThemePalette
    {
        public string Key;
        public string DisplayName;

        public Color WindowBg, ChromeBg, ToolBarBg, ToolBarBorder, Border, BorderStrong;
        public Color TabBarBg, TabActiveBg, TabInactiveBg, TabHoverBg, TabText, TabTextInactive, TabCloseHover;
        public Color MenuBg, MenuHover, Accent, AccentHover, AccentSoft, AccentText, AccentDisabled;
        public Color TextPrimary, TextSecondary, TextMuted;
        public Color EditorBg, EditorFg, EditorSelection;
        public Color HeaderBg, HeaderActiveBg, HeaderFg, HeaderInfoFg, HeaderBorder, HeaderAccent, HeaderCloseHover;
        public Color PanelBg, InputBg, InputBorder, InputFocus, ButtonBg, ButtonHover, ButtonPressed, ButtonBorder;
        public Color StatusBg, StatusFg, StatusSeparator, StatusStrong;
        public Color ToolbarHover, ToolbarPressed, ToolbarToggleBg, ToolbarIcon, ToolbarIconDisabled;
        public Color WelcomeBg, CardBg, CardBorder, CardHover;
        public Color FindMatchInput, FindNoMatch;

        // Diff colours
        public Color DiffOnlyLeftBg, DiffOnlyLeftFrag, DiffOnlyLeftBgCur, DiffOnlyLeftFragCur;
        public Color DiffOnlyRightBg, DiffOnlyRightFrag, DiffOnlyRightBgCur, DiffOnlyRightFragCur;
        public Color DiffModifiedBg, DiffModifiedFrag, DiffModifiedBgCur, DiffModifiedFragCur;
        public Color OverviewOnlyLeft, OverviewOnlyRight, OverviewModified, OverviewTrack;
        public Color SearchAllBg, SearchCurrentBg;
    }

    public static class Theme
    {
        public static readonly ThemePalette Light = BuildLight();
        public static readonly ThemePalette EyeCare = BuildEyeCare();
        public static readonly ThemePalette Dark = BuildDark();
        public static ThemePalette Current = Light;

        public static ThemePalette[] All => new[] { Light, EyeCare, Dark };

        public static ThemePalette Find(string key)
        {
            if (string.Equals(key, "eye", StringComparison.OrdinalIgnoreCase)) return EyeCare;
            if (string.Equals(key, "dark", StringComparison.OrdinalIgnoreCase)) return Dark;
            return Light;
        }

        public static void Set(string key)
        {
            Current = Find(key);
        }

        private static Color C(uint argb) => Color.FromArgb(unchecked((int)argb));

        private static ThemePalette BuildLight()
        {
            var p = new ThemePalette
            {
                Key = "light", DisplayName = "明亮",
                WindowBg = C(0xFFFFFFFF), ChromeBg = C(0xFFF4F6FA), ToolBarBg = C(0xFFF8FAFD), ToolBarBorder = C(0xFFDCE3EE),
                Border = C(0xFFDCE3EE), BorderStrong = C(0xFFC5CFDE),
                TabBarBg = C(0xFFECEFF5), TabActiveBg = C(0xFFFFFFFF), TabInactiveBg = C(0xFFE4E9F2), TabHoverBg = C(0xFFEDF2FA),
                TabText = C(0xFF1F2A3D), TabTextInactive = C(0xFF5D6B82), TabCloseHover = C(0xFFE5484D),
                MenuBg = C(0xFFFFFFFF), MenuHover = C(0xFFEAF1FE),
                Accent = C(0xFF2563EB), AccentHover = C(0xFF1D4ED8), AccentSoft = C(0xFFE7F0FF), AccentText = C(0xFFFFFFFF), AccentDisabled = C(0xFFA9BDE3),
                TextPrimary = C(0xFF1F2937), TextSecondary = C(0xFF5B6779), TextMuted = C(0xFF98A2B3),
                EditorBg = C(0xFFFFFFFF), EditorFg = C(0xFF1E232B), EditorSelection = C(0xFFCFE2FF),
                HeaderBg = C(0xFFEDF3FC), HeaderActiveBg = C(0xFFDDE9FB), HeaderFg = C(0xFF26364E), HeaderInfoFg = C(0xFF64748B),
                HeaderBorder = C(0xFFD5DFEE), HeaderAccent = C(0xFF2563EB), HeaderCloseHover = C(0xFFE5484D),
                PanelBg = C(0xFFF7F9FC), InputBg = C(0xFFFFFFFF), InputBorder = C(0xFFC9D3E0), InputFocus = C(0xFF2563EB),
                ButtonBg = C(0xFFFFFFFF), ButtonHover = C(0xFFF0F5FF), ButtonPressed = C(0xFFE1ECFF), ButtonBorder = C(0xFFC9D3E0),
                StatusBg = C(0xFFF1F4F9), StatusFg = C(0xFF4B586B), StatusSeparator = C(0xFFD3DAE5), StatusStrong = C(0xFF1F2937),
                ToolbarHover = C(0xFFE7EEFA), ToolbarPressed = C(0xFFD8E5FA), ToolbarToggleBg = C(0xFFDBE8FD), ToolbarIcon = C(0xFF3B4A61), ToolbarIconDisabled = C(0xFFB5BFCD),
                WelcomeBg = C(0xFFF6F8FC), CardBg = C(0xFFFFFFFF), CardBorder = C(0xFFDCE4F0), CardHover = C(0xFFF4F8FF),
                FindMatchInput = C(0xFF1F2937), FindNoMatch = C(0xFFD92D20),

                DiffOnlyLeftBg = C(0xFFDDF3D6), DiffOnlyLeftFrag = C(0xFFA9E39A), DiffOnlyLeftBgCur = C(0xFFC2EBB6), DiffOnlyLeftFragCur = C(0xFF8ED97D),
                DiffOnlyRightBg = C(0xFFFBE0E0), DiffOnlyRightFrag = C(0xFFF3B0B3), DiffOnlyRightBgCur = C(0xFFF7C6C7), DiffOnlyRightFragCur = C(0xFFEB969A),
                DiffModifiedBg = C(0xFFFFF2C2), DiffModifiedFrag = C(0xFFFFD25C), DiffModifiedBgCur = C(0xFFFFE596), DiffModifiedFragCur = C(0xFFFFBF2E),
                OverviewOnlyLeft = C(0xFF5FBF4A), OverviewOnlyRight = C(0xFFE05C61), OverviewModified = C(0xFFE5A100), OverviewTrack = C(0xFFF0F3F8),
                SearchAllBg = C(0xFFB9DCFF), SearchCurrentBg = C(0xFF4D9BFF)
            };
            return p;
        }

        private static ThemePalette BuildEyeCare()
        {
            var p = new ThemePalette
            {
                Key = "eye", DisplayName = "护眼",
                WindowBg = C(0xFFF3F7EC), ChromeBg = C(0xFFE9EFDF), ToolBarBg = C(0xFFEDF2E5), ToolBarBorder = C(0xFFCDD9BF),
                Border = C(0xFFCDD9BF), BorderStrong = C(0xFFB7C8A6),
                TabBarBg = C(0xFFE2EAD8), TabActiveBg = C(0xFFF3F7EC), TabInactiveBg = C(0xFFD8E2CC), TabHoverBg = C(0xFFE4ECDA),
                TabText = C(0xFF223326), TabTextInactive = C(0xFF52644F), TabCloseHover = C(0xFFD64545),
                MenuBg = C(0xFFF5F8EF), MenuHover = C(0xFFDCE9CE),
                Accent = C(0xFF2E7D4F), AccentHover = C(0xFF23663F), AccentSoft = C(0xFFD9EAD0), AccentText = C(0xFFFFFFFF), AccentDisabled = C(0xFF9DBBA5),
                TextPrimary = C(0xFF223326), TextSecondary = C(0xFF51624F), TextMuted = C(0xFF8D9E88),
                EditorBg = C(0xFFE7F0DC), EditorFg = C(0xFF223026), EditorSelection = C(0xFFC5DDB4),
                HeaderBg = C(0xFFDCE8CF), HeaderActiveBg = C(0xFFC9DEB8), HeaderFg = C(0xFF233A29), HeaderInfoFg = C(0xFF5B7059),
                HeaderBorder = C(0xFFC5D5B7), HeaderAccent = C(0xFF2E7D4F), HeaderCloseHover = C(0xFFD64545),
                PanelBg = C(0xFFEDF3E4), InputBg = C(0xFFF7FAF2), InputBorder = C(0xFFB9CBA9), InputFocus = C(0xFF2E7D4F),
                ButtonBg = C(0xFFF7FAF2), ButtonHover = C(0xFFE3F0D9), ButtonPressed = C(0xFFD2E6C4), ButtonBorder = C(0xFFB9CBA9),
                StatusBg = C(0xFFE4ECDA), StatusFg = C(0xFF445843), StatusSeparator = C(0xFFC3D2B5), StatusStrong = C(0xFF223326),
                ToolbarHover = C(0xFFDCE9CF), ToolbarPressed = C(0xFFCFE2BF), ToolbarToggleBg = C(0xFFCDE2BC), ToolbarIcon = C(0xFF344C39), ToolbarIconDisabled = C(0xFFA7B8A1),
                WelcomeBg = C(0xFFEEF4E5), CardBg = C(0xFFF8FBF3), CardBorder = C(0xFFCCDCC0), CardHover = C(0xFFE8F2DF),
                FindMatchInput = C(0xFF223026), FindNoMatch = C(0xFFC62828),

                DiffOnlyLeftBg = C(0xFFC2E9B2), DiffOnlyLeftFrag = C(0xFF93D97F), DiffOnlyLeftBgCur = C(0xFFB0E19E), DiffOnlyLeftFragCur = C(0xFF7CCB66),
                DiffOnlyRightBg = C(0xFFF7D2D2), DiffOnlyRightFrag = C(0xFFEDA5A8), DiffOnlyRightBgCur = C(0xFFF2BEBE), DiffOnlyRightFragCur = C(0xFFE28C90),
                DiffModifiedBg = C(0xFFFFEAA0), DiffModifiedFrag = C(0xFFFFCA3D), DiffModifiedBgCur = C(0xFFFFDD6E), DiffModifiedFragCur = C(0xFFF5B000),
                OverviewOnlyLeft = C(0xFF4FA83A), OverviewOnlyRight = C(0xFFD95358), OverviewModified = C(0xFFD99400), OverviewTrack = C(0xFFE0EAD5),
                SearchAllBg = C(0xFFB7D7F5), SearchCurrentBg = C(0xFF5B9BE6)
            };
            return p;
        }

        private static ThemePalette BuildDark()
        {
            var p = new ThemePalette
            {
                Key = "dark", DisplayName = "深色",
                WindowBg = C(0xFF1E222A), ChromeBg = C(0xFF252A33), ToolBarBg = C(0xFF262B34), ToolBarBorder = C(0xFF363E4B),
                Border = C(0xFF353D49), BorderStrong = C(0xFF46505F),
                TabBarBg = C(0xFF1A1F26), TabActiveBg = C(0xFF2B323D), TabInactiveBg = C(0xFF20252E), TabHoverBg = C(0xFF2A313C),
                TabText = C(0xFFE7ECF3), TabTextInactive = C(0xFF9AA5B5), TabCloseHover = C(0xFFE5484D),
                MenuBg = C(0xFF262B34), MenuHover = C(0xFF33445F),
                Accent = C(0xFF4C8DFF), AccentHover = C(0xFF3B7BEE), AccentSoft = C(0xFF2B3D5C), AccentText = C(0xFFFFFFFF), AccentDisabled = C(0xFF566885),
                TextPrimary = C(0xFFE6EBF2), TextSecondary = C(0xFFA6B0BF), TextMuted = C(0xFF6F7B8C),
                EditorBg = C(0xFF171B21), EditorFg = C(0xFFD8DFE9), EditorSelection = C(0xFF2E4A72),
                HeaderBg = C(0xFF242B36), HeaderActiveBg = C(0xFF2D3A4F), HeaderFg = C(0xFFD5E0F0), HeaderInfoFg = C(0xFF8E9BAE),
                HeaderBorder = C(0xFF353E4B), HeaderAccent = C(0xFF5B9BFF), HeaderCloseHover = C(0xFFE5484D),
                PanelBg = C(0xFF222731), InputBg = C(0xFF1A1F27), InputBorder = C(0xFF3C4553), InputFocus = C(0xFF5B9BFF),
                ButtonBg = C(0xFF2B323D), ButtonHover = C(0xFF344050), ButtonPressed = C(0xFF3B4B62), ButtonBorder = C(0xFF414B5A),
                StatusBg = C(0xFF1F242C), StatusFg = C(0xFFA8B3C2), StatusSeparator = C(0xFF3B4350), StatusStrong = C(0xFFE6EBF2),
                ToolbarHover = C(0xFF323D4D), ToolbarPressed = C(0xFF3A4A63), ToolbarToggleBg = C(0xFF30466B), ToolbarIcon = C(0xFFC3CEDD), ToolbarIconDisabled = C(0xFF5A6575),
                WelcomeBg = C(0xFF1B2027), CardBg = C(0xFF242A33), CardBorder = C(0xFF353E4A), CardHover = C(0xFF2C3542),
                FindMatchInput = C(0xFFE6EBF2), FindNoMatch = C(0xFFFF7B7B),

                DiffOnlyLeftBg = C(0xFF214A33), DiffOnlyLeftFrag = C(0xFF2F744A), DiffOnlyLeftBgCur = C(0xFF2A5C3F), DiffOnlyLeftFragCur = C(0xFF3C8C5A),
                DiffOnlyRightBg = C(0xFF552831), DiffOnlyRightFrag = C(0xFF833B47), DiffOnlyRightBgCur = C(0xFF69323D), DiffOnlyRightFragCur = C(0xFF9B4654),
                DiffModifiedBg = C(0xFF4F4420), DiffModifiedFrag = C(0xFF857025), DiffModifiedBgCur = C(0xFF625426), DiffModifiedFragCur = C(0xFFA58A2D),
                OverviewOnlyLeft = C(0xFF57C27A), OverviewOnlyRight = C(0xFFF06A70), OverviewModified = C(0xFFF2B233), OverviewTrack = C(0xFF232A34),
                SearchAllBg = C(0xFF2E4F7A), SearchCurrentBg = C(0xFF3F7AD6)
            };
            return p;
        }
    }

    /// <summary>UI 字体缓存。</summary>
    public static class UiFonts
    {
        public static readonly string UiFamily = PickUiFamily();
        private static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>();

        private static string PickUiFamily()
        {
            try
            {
                using (var installed = new InstalledFontCollection())
                {
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var f in installed.Families) names.Add(f.Name);
                    if (names.Contains("Microsoft YaHei UI")) return "Microsoft YaHei UI";
                    if (names.Contains("Microsoft YaHei")) return "Microsoft YaHei";
                    if (names.Contains("Segoe UI")) return "Segoe UI";
                }
            }
            catch { }
            return SystemFonts.MessageBoxFont.FontFamily.Name;
        }

        public static Font Get(float size, FontStyle style = FontStyle.Regular)
        {
            string key = size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            Font f;
            if (!Cache.TryGetValue(key, out f))
            {
                f = new Font(UiFamily, size, style, GraphicsUnit.Point);
                Cache[key] = f;
            }
            return f;
        }

        public static bool IsInstalled(string family)
        {
            if (string.IsNullOrWhiteSpace(family)) return false;
            try
            {
                using (var f = new FontFamily(family)) { return true; }
            }
            catch { return false; }
        }
    }

    public sealed class ThemeColorTable : ProfessionalColorTable
    {
        private readonly ThemePalette _p;
        public ThemeColorTable(ThemePalette p) { _p = p; UseSystemColors = false; }

        public override Color MenuStripGradientBegin => _p.MenuBg;
        public override Color MenuStripGradientEnd => _p.MenuBg;
        public override Color ToolStripDropDownBackground => _p.MenuBg;
        public override Color ImageMarginGradientBegin => _p.MenuBg;
        public override Color ImageMarginGradientMiddle => _p.MenuBg;
        public override Color ImageMarginGradientEnd => _p.MenuBg;
        public override Color MenuBorder => _p.BorderStrong;
        public override Color MenuItemBorder => _p.MenuHover;
        public override Color MenuItemSelected => _p.MenuHover;
        public override Color MenuItemSelectedGradientBegin => _p.MenuHover;
        public override Color MenuItemSelectedGradientEnd => _p.MenuHover;
        public override Color MenuItemPressedGradientBegin => _p.MenuHover;
        public override Color MenuItemPressedGradientEnd => _p.MenuHover;
        public override Color SeparatorDark => _p.Border;
        public override Color SeparatorLight => _p.Border;
        public override Color CheckBackground => _p.MenuHover;
        public override Color CheckSelectedBackground => _p.MenuHover;
        public override Color CheckPressedBackground => _p.MenuHover;
    }

    public sealed class ThemeMenuRenderer : ToolStripProfessionalRenderer
    {
        public ThemeMenuRenderer() : base(new ThemeColorTable(Theme.Current)) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            var p = Theme.Current;
            using (var b = new SolidBrush(p.MenuBg)) e.Graphics.FillRectangle(b, e.AffectedBounds);
            if (e.ToolStrip is MenuStrip)
            {
                using (var pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, e.ToolStrip.Height - 1, e.ToolStrip.Width, e.ToolStrip.Height - 1);
            }
            else if (e.ToolStrip is ToolStripDropDown)
            {
                using (var pen = new Pen(p.BorderStrong)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // 边框已在背景绘制时处理
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var p = Theme.Current;
            e.TextColor = e.Item.Enabled ? p.TextPrimary : p.TextMuted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Enabled ? Theme.Current.TextSecondary : Theme.Current.TextMuted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var p = Theme.Current;
            if (e.Item.Selected && e.Item.Enabled)
            {
                Rectangle r = new Rectangle(3, 1, e.Item.Width - 6, e.Item.Height - 2);
                using (var b = new SolidBrush(p.MenuHover))
                using (var path = Gfx.RoundRect(r, 4))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(b, path);
                }
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            if (r.Width <= 0 || r.Height <= 0)
            {
                r = new Rectangle(8, (e.Item.Height - 14) / 2, 14, 14);
            }
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            using (var pen = new Pen(p.Accent, Math.Max(1.8f, r.Height / 8f)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - r.Width * 0.28f, cy + r.Height * 0.02f),
                    new PointF(cx - r.Width * 0.06f, cy + r.Height * 0.24f),
                    new PointF(cx + r.Width * 0.32f, cy - r.Height * 0.24f)
                });
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var p = Theme.Current;
            var b = e.Item.Bounds;
            int x1 = b.Left + 30, x2 = b.Right - 8;
            int y = b.Top + b.Height / 2;
            using (var pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, x1, y, x2, y);
        }
    }

    /// <summary>绘图工具。</summary>
    public static class Gfx
    {
        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0) { path.AddRectangle(r); return path; }
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color color)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(color))
            using (var p = RoundRect(r, radius)) g.FillPath(b, p);
            g.SmoothingMode = old;
        }

        public static void DrawRound(Graphics g, Rectangle r, int radius, Color color, float width = 1f)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, width))
            using (var p = RoundRect(r, radius)) g.DrawPath(pen, p);
            g.SmoothingMode = old;
        }

        public static Color Blend(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static string Ellipsize(Graphics g, string text, Font font, int maxWidth, TextFormatFlags flags = TextFormatFlags.NoPrefix)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return string.Empty;
            var proposed = new Size(maxWidth, 10000);
            var size = TextRenderer.MeasureText(g, text, font, proposed, flags | TextFormatFlags.WordBreak);
            if (size.Width <= maxWidth) return text;
            // binary search for a fitting prefix with ellipsis
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                string cand = text.Substring(0, mid) + "…";
                var s = TextRenderer.MeasureText(g, cand, font, proposed, flags | TextFormatFlags.SingleLine);
                if (s.Width <= maxWidth) lo = mid; else hi = mid - 1;
            }
            return lo <= 0 ? "…" : text.Substring(0, lo).TrimEnd() + "…";
        }

        public static string FormatNumber(int n)
        {
            return n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
