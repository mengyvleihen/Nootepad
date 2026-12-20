using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>窗格顶部标题条：显示文件路径、编码/换行/修改状态与关闭按钮。</summary>
    public sealed class PaneHeader : Control
    {
        private string _path = "";
        private string _info = "";
        private bool _active;
        private bool _modified;
        private bool _closeHover;
        private readonly ToolTip _tip = new ToolTip();
        private Rectangle _closeRect;

        public event Action Activated;
        public event Action CloseClicked;

        public PaneHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Ui.Px(29);
            TabStop = false;
            _tip.InitialDelay = 500;
        }

        public void SetContent(string path, string info, bool modified)
        {
            bool changed = _path != path || _info != info || _modified != modified;
            _path = path ?? "";
            _info = info ?? "";
            _modified = modified;
            _tip.SetToolTip(this, _path);
            if (changed) Invalidate();
        }

        public void SetActive(bool active)
        {
            if (_active != active) { _active = active; Invalidate(); }
        }

        public void ApplyTheme() { Invalidate(); }

        private void LayoutParts()
        {
            int cs = Ui.Px(20);
            _closeRect = new Rectangle(Width - cs - Ui.Px(5), (Height - cs) / 2, cs, cs);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutParts(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            LayoutParts();
            g.Clear(_active ? p.HeaderActiveBg : p.HeaderBg);
            if (_active)
            {
                using (var b = new SolidBrush(p.HeaderAccent))
                    g.FillRectangle(b, 0, 0, Ui.Px(3), Height);
            }
            using (var pen = new Pen(p.HeaderBorder))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            // 信息文字（右侧，关闭按钮左边）
            var infoFont = UiFonts.Get(8.5f);
            var pathFont = UiFonts.Get(9f, _active ? FontStyle.Bold : FontStyle.Regular);
            int infoMax = Math.Max(0, Width / 2 - Ui.Px(10));
            string infoShown = Gfx.Ellipsize(g, _info, infoFont, infoMax);
            int infoW = string.IsNullOrEmpty(infoShown) ? 0 : TextRenderer.MeasureText(g, infoShown, infoFont, new Size(10000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            int right = _closeRect.Left - Ui.Px(8);
            if (infoW > 0)
            {
                var ir = new Rectangle(right - infoW, 0, infoW, Height - 1);
                TextRenderer.DrawText(g, infoShown, infoFont, ir, _modified ? p.HeaderFg : p.HeaderInfoFg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                if (_modified)
                {
                    // 已修改时在信息前画一个小圆点，颜色醒目
                    int d = Ui.Px(6);
                    using (var b = new SolidBrush(p.Accent))
                        g.FillEllipse(b, ir.Left - d - Ui.Px(5), (Height - 1 - d) / 2f, d, d);
                    right = ir.Left - d - Ui.Px(8);
                }
            }
            int left = Ui.Px(10);
            int textW = Math.Max(10, right - left - Ui.Px(6));
            string pathShown = Gfx.Ellipsize(g, _path, pathFont, textW);
            var pr = new Rectangle(left, 0, textW, Height - 1);
            TextRenderer.DrawText(g, pathShown, pathFont, pr, p.HeaderFg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            // 关闭按钮
            if (_closeHover)
            {
                Gfx.FillRound(g, _closeRect, Ui.Px(4), p.HeaderCloseHover);
                using (var pen = new Pen(Color.White, Ui.Pxf(1.55f)))
                {
                    int m = Ui.Px(6);
                    g.DrawLine(pen, _closeRect.Left + m, _closeRect.Top + m, _closeRect.Right - m - 1, _closeRect.Bottom - m - 1);
                    g.DrawLine(pen, _closeRect.Right - m - 1, _closeRect.Top + m, _closeRect.Left + m, _closeRect.Bottom - m - 1);
                }
            }
            else
            {
                using (var pen = new Pen(p.HeaderInfoFg, Ui.Pxf(1.35f)))
                {
                    int m = Ui.Px(6);
                    g.DrawLine(pen, _closeRect.Left + m, _closeRect.Top + m, _closeRect.Right - m - 1, _closeRect.Bottom - m - 1);
                    g.DrawLine(pen, _closeRect.Right - m - 1, _closeRect.Top + m, _closeRect.Left + m, _closeRect.Bottom - m - 1);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hov = _closeRect.Contains(e.Location);
            if (hov != _closeHover) { _closeHover = hov; Cursor = hov ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_closeHover) { _closeHover = false; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_closeRect.Contains(e.Location))
            {
                if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle)
                {
                    var h = CloseClicked; if (h != null) h();
                }
                return;
            }
            var a = Activated; if (a != null) a();
        }
    }

    /// <summary>编辑器右侧的差异概览条：按行位置绘制色条，点击跳转到相应差异。</summary>
    public sealed class DiffOverview : Control
    {
        private IList<DiffHunk> _hunks;
        private int _lineCount;
        private bool _isLeft;
        private int _current = -1;
        private readonly List<Rectangle> _marks = new List<Rectangle>();
        private readonly ToolTip _tip = new ToolTip();

        public event Action<int> HunkClicked;

        public DiffOverview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = Ui.Px(13);
            TabStop = false;
            _tip.SetToolTip(this, "差异概览：每一条色块代表一处差异，点击可跳转");
        }

        public void SetData(IList<DiffHunk> hunks, int lineCount, bool isLeft, int currentHunk)
        {
            _hunks = hunks;
            _lineCount = lineCount;
            _isLeft = isLeft;
            _current = currentHunk;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.OverviewTrack);
            using (var pen = new Pen(p.HeaderBorder)) g.DrawLine(pen, 0, 0, 0, Height);
            _marks.Clear();
            if (_hunks == null || _hunks.Count == 0) return;
            int top = Ui.Px(6), bottom = Height - Ui.Px(6);
            int track = Math.Max(1, bottom - top);
            int denom = Math.Max(1, _lineCount);
            for (int i = 0; i < _hunks.Count; i++)
            {
                var h = _hunks[i];
                int start = _isLeft ? h.LeftStart : h.RightStart;
                int count = _isLeft ? h.LeftCount : h.RightCount;
                int startClamped = Math.Max(0, Math.Min(_lineCount, start));
                float yF = top + track * (startClamped / (float)denom);
                int hgt = Math.Max(Ui.Px(3), (int)Math.Round(track * (count / (float)denom)));
                int y = (int)Math.Round(yF);
                if (startClamped >= _lineCount) y = bottom - hgt;
                if (y + hgt > bottom) y = bottom - hgt;
                if (y < top) y = top;
                bool cur = i == _current;
                int w = cur ? Width - Ui.Px(1) : Ui.Px(6);
                int x = cur ? 1 : (Width - 1 - w) / 2 + 1;
                var r = new Rectangle(x, y, w, hgt);
                Color c = h.DominantKind == LineDiffKind.OnlyLeft ? p.OverviewOnlyLeft
                    : h.DominantKind == LineDiffKind.OnlyRight ? p.OverviewOnlyRight : p.OverviewModified;
                if (cur) c = Gfx.Blend(c, Color.Black, 0.18);
                Gfx.FillRound(g, r, Math.Min(Ui.Px(2), r.Width / 2), c);
                _marks.Add(new Rectangle(1, y - Ui.Px(1), Width - 2, hgt + Ui.Px(2)));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = _marks.Count > 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _marks.Count == 0 || _hunks == null) return;
            int best = -1, bestDist = int.MaxValue;
            for (int i = 0; i < _marks.Count && i < _hunks.Count; i++)
            {
                if (_marks[i].Contains(e.Location)) { best = i; break; }
                int cy = _marks[i].Top + _marks[i].Height / 2;
                int d = Math.Abs(cy - e.Y);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            if (best >= 0)
            {
                var h = HunkClicked; if (h != null) h(_hunks[best].Index);
            }
        }
    }

    /// <summary>编辑窗格左侧的“对比起始点”滑钮：滑钮固定在上方 1/4 高度处，
    /// 上下拖动会让文本随之滚动、光标跟随滑钮所指的行；松开后该行即成为本窗格的对比起始行。</summary>
    public sealed class CompareStartGutter : Control
    {
        private readonly EditorPane _owner;
        private readonly ToolTip _tip = new ToolTip();
        private bool _hover;
        private bool _dragging;
        private float _acc;
        private int _lastY;
        private int _dragLine;

        public CompareStartGutter(EditorPane owner)
        {
            _owner = owner;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = Ui.Px(20);
            TabStop = false;
            _tip.InitialDelay = 300;
        }

        private bool InKnob(int y)
        {
            return Math.Abs(y - _owner.StartKnobY) <= Ui.Px(13);
        }

        private void UpdateTip()
        {
            int line = _owner.CompareStartLine;
            string cur = line > 0 ? "第 " + (line + 1) + " 行" : "第 1 行（默认，从头开始对比）";
            _tip.SetToolTip(this,
                "对比起始点：" + cur +
                "\n上下拖动滑钮：文本与光标随之移动，松开后滑钮所在行即成为对比起点（该行停在窗口上方 1/4 处）" +
                "\n双击滑钮可复位到第 1 行");
        }

        public void NotifyStateChanged()
        {
            UpdateTip();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            UpdateTip();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.PanelBg);
            using (var pen = new Pen(p.HeaderBorder)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);

            int cx = (Width - 1) / 2;
            int ky = _owner.StartKnobY;
            bool active = _dragging || _hover;
            int top = Ui.Px(5), bottom = Math.Max(top, Height - Ui.Px(5));
            // 轨道：滑钮之上为“起点之前（不参与对比）”，之下为“起点之后（参与对比）”
            using (var pen = new Pen(p.Border, Math.Max(1f, Ui.Pxf(1.2f))))
            {
                if (ky > top) g.DrawLine(pen, cx, top, cx, Math.Min(bottom, ky));
                if (ky < bottom)
                {
                    using (var pen2 = new Pen(Gfx.Blend(p.Accent, p.PanelBg, active ? 0.25 : 0.5), Math.Max(1f, Ui.Pxf(1.8f))))
                        g.DrawLine(pen2, cx, Math.Max(top, ky), cx, bottom);
                }
            }
            // 滑钮
            int kw = Ui.Px(13), kh = Ui.Px(21);
            var kr = new Rectangle(cx - kw / 2, ky - kh / 2, kw, kh);
            if (active)
                Gfx.FillRound(g, new Rectangle(kr.X - Ui.Px(3), kr.Y - Ui.Px(3), kr.Width + Ui.Px(6), kr.Height + Ui.Px(6)), Ui.Px(9), p.AccentSoft);
            Gfx.FillRound(g, kr, Ui.Px(5), active ? p.AccentHover : p.Accent);
            using (var pen = new Pen(p.AccentText, Math.Max(1f, Ui.Pxf(1.4f))) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                int x1 = cx - Ui.Px(2), x2 = cx + Ui.Px(2);
                g.DrawLine(pen, x1, ky - Ui.Px(3), x2, ky - Ui.Px(3));
                g.DrawLine(pen, x1, ky + Ui.Px(3), x2, ky + Ui.Px(3));
            }
        }

        private void StepLine(int dir)
        {
            var o = _owner;
            int before = o.FirstVisiblePhysicalRow;
            o.ScrollByPhysicalLines(dir);
            if (o.FirstVisiblePhysicalRow == before) return;
            int line = o.LineAtClientY(o.StartKnobY);
            if (line < 0) line = 0;
            if (line != _dragLine)
            {
                _dragLine = line;
                o.PreviewCompareStartLine(line);
                o.SetCompareStartLine(line);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                int dy = e.Y - _lastY;
                _lastY = e.Y;
                if (dy == 0) return;
                _acc += dy;
                int lh = Math.Max(1, _owner.LineHeightNow);
                while (_acc >= lh) { _acc -= lh; StepLine(1); }
                while (_acc <= -lh) { _acc += lh; StepLine(-1); }
                return;
            }
            bool hov = InKnob(e.Y);
            if (hov != _hover)
            {
                _hover = hov;
                Cursor = hov ? Cursors.SizeNS : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_dragging && _hover) { _hover = false; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _dragging) return;
            if (!InKnob(e.Y)) return;
            var view = _owner.OwnerView;
            if (view == null || !view.IsCompare) return;
            view.SetActivePane(_owner);
            _dragging = true;
            _hover = true;
            _acc = 0;
            _lastY = e.Y;
            _dragLine = _owner.LineAtClientY(_owner.StartKnobY);
            Capture = true;
            Cursor = Cursors.SizeNS;
            _owner.PreviewCompareStartLine(_dragLine);
            _owner.SetCompareStartLine(_dragLine);
            UpdateTip();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging && e.Button == MouseButtons.Left) EndDrag(true);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (_dragging && !Capture) EndDrag(true);
        }

        private void EndDrag(bool commit)
        {
            if (!_dragging) return;
            _dragging = false;
            Capture = false;
            _hover = InKnob(_lastY);
            Cursor = _hover ? Cursors.SizeNS : Cursors.Default;
            if (commit)
            {
                int line = Math.Max(0, _dragLine);
                _owner.AlignLineToKnob(line, true);
                var view = _owner.OwnerView;
                if (view != null) view.SetPaneCompareStart(_owner, line);
            }
            UpdateTip();
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left || !InKnob(e.Y)) return;
            var view = _owner.OwnerView;
            if (view == null || !view.IsCompare) return;
            // 双击复位到第 1 行（从头开始对比）
            _dragLine = 0;
            _owner.ScrollTopToLine(0);
            _owner.PreviewCompareStartLine(0);
            _owner.SetCompareStartLine(0);
            view.SetPaneCompareStart(_owner, 0);
            UpdateTip();
            Invalidate();
        }

        /// <summary>仅用于自动化截图自测：模拟按住滑钮拖动若干行后松开（正数向下、负数向上）。</summary>
        public void SimulateDrag(int lines)
        {
            var view = _owner.OwnerView;
            if (view == null || !view.IsCompare) return;
            view.SetActivePane(_owner);
            _dragging = true;
            _hover = true;
            _acc = 0;
            _lastY = _owner.StartKnobY;
            _dragLine = _owner.LineAtClientY(_owner.StartKnobY);
            int n = Math.Abs(lines), dir = lines >= 0 ? 1 : -1;
            for (int i = 0; i < n; i++) StepLine(dir);
            EndDrag(true);
        }
    }

    /// <summary>单个编辑窗格：标题条 + RichTextBox + 差异概览条，并负责差异/搜索高亮的渲染。</summary>
    /// <summary>在 RichEdit 每次绘制前通知宿主：用于只对视口（可见区域）着色，长文档滚动/切换差异无需重排全文。</summary>
    internal sealed class EditorRichBox : RichTextBox
    {
        public Action BeforePaint;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x000F /* WM_PAINT */ && BeforePaint != null && !IsDisposed)
            {
                try { BeforePaint(); } catch { }
            }
            base.WndProc(ref m);
        }
    }

    public sealed class EditorPane : Control
    {
        private struct FmtSpan
        {
            public int Start, Length;
            public Color Color;
        }

        private readonly MainForm _main;
        private readonly DocumentView _view;
        private readonly PaneHeader _header;
        private readonly RichTextBox _rtb;
        private readonly DiffOverview _overview;
        private readonly CompareStartGutter _startGutter;
        private int[] _lineStarts = new int[] { 0 };
        private int _compareStartLine;
        private const int FastTextThreshold = 120000;
        private bool _loading;
        private bool _suppressTextChanged;
        private int _suppressTextGen;
        private bool _formatting;
        private bool _isLeft;
        private DiffResult _diff;
        private LineMark[] _marks;
        private int _currentHunk = -1;
        private List<SearchMatch> _searchMarks;
        private int _searchCurrent = -1;
        private bool _overviewVisible;
        private int _cachedChars;
        private int _cachedWords;
        private string _cachedStatsText;
        // 视口高亮状态：_hlFrom.._hlTo 为当前已着色的逻辑行区间 [From, To)，_hlVersion 为对应的 _fmtVersion
        private int _fmtVersion = 1;
        private int _hlVersion = -1;
        private int _hlFrom;
        private int _hlTo;

        public EditorPane(MainForm main, DocumentView view, TextDocument doc, string text, bool modified, TextIndex index = null)
        {
            _main = main;
            _view = view;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Current.WindowBg;

            _header = new PaneHeader { Dock = DockStyle.None };
            _header.SetContent(doc.TitlePath, "", modified);
            _header.Activated += () => { _main.SetActivePane(this); FocusEditor(); };
            _header.CloseClicked += () => _main.ClosePaneRequested(this);

            _overview = new DiffOverview { Visible = false };
            _overview.HunkClicked += idx => { _main.SetActivePane(this); _view.JumpToHunk(idx); };

            _startGutter = new CompareStartGutter(this) { Visible = false };

            var box = new EditorRichBox
            {
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.None,
                DetectUrls = false,
                HideSelection = false,
                AcceptsTab = true,
                AutoWordSelection = false,
                MaxLength = int.MaxValue,
                ShortcutsEnabled = true,
                BackColor = Theme.Current.EditorBg,
                ForeColor = Theme.Current.EditorFg,
                ScrollBars = RichTextBoxScrollBars.ForcedVertical
            };
            box.BeforePaint = OnEditorBeforePaint;
            _rtb = box;
            _rtb.TextChanged += OnRtbTextChanged;
            _rtb.SelectionChanged += OnRtbSelectionChanged;
            _rtb.Enter += (s, e) => { _main.SetActivePane(this); };
            _rtb.MouseDown += (s, e) => { _main.SetActivePane(this); };
            _rtb.VScroll += (s, e) => { if (!_formatting && !_loading) _view.OnPaneScrolled(this); };
            _rtb.HandleCreated += (s, e) =>
            {
                Native.SetMargins(_rtb.Handle, Ui.Px(10), Ui.Px(8));
                // 关闭自动按词选择：否则超长中文文本加载/重排会慢几十倍
                Native.DisableAutoWordSelection(_rtb.Handle);
                if (_suppressTextChanged) SuppressTextChangedUntilIdle();
            };
            if (_main.EditorContextMenu != null) _rtb.ContextMenuStrip = _main.EditorContextMenu;
            _rtb.MouseWheel += (s, e) =>
            {
                if ((Control.ModifierKeys & Keys.Control) != 0)
                {
                    _main.ZoomBy(e.Delta > 0 ? 1 : -1);
                }
            };

            Controls.Add(_overview);
            Controls.Add(_startGutter);
            Controls.Add(_rtb);
            Controls.Add(_header);

            Doc = doc;
            _loading = true;
            _suppressTextChanged = true;
            _compareStartLine = 0;
            _hlFrom = _hlTo = 0;
            _hlVersion = -1;
            // 先在空控件上设置字体与换行选项，再创建句柄，避免对超长文本重复排版
            _rtb.Font = CreateEditorFont();
            var cfg = _main.Config;
            _rtb.WordWrap = cfg.WordWrap;
            _rtb.ScrollBars = cfg.WordWrap ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.Both;
            // 快速路径：直接 WM_SETTEXT（已关闭自动按词选择），5MB 文本约 0.2~0.3 秒
            Native.SetTextFast(_rtb.Handle, text ?? "");
            _rtb.Select(0, 0);
            Diag.Log("pane text set");
            _loading = false;
            Doc.IsModified = modified;
            _rtb.Modified = modified;
            // 行索引与字数通常已在后台加载线程算好，这里直接复用，避免再次遍历全文
            if (index != null && index.LineStarts != null && index.LineStarts.Length > 0
                && index.LineStarts[index.LineStarts.Length - 1] <= _rtb.TextLength)
            {
                _lineStarts = index.LineStarts;
                _cachedChars = index.Chars;
                _cachedWords = index.Words;
                _cachedStatsText = null;
            }
            else
            {
                RebuildLineStarts(text ?? "");
            }
            Diag.Log("pane line starts built lines=" + _lineStarts.Length);
            SuppressTextChangedUntilIdle();
            UpdateHeader();
            UpdateOverviewVisibility();
            Diag.Log("pane ctor end");
        }

        public RichTextBox Editor { get { return _rtb; } }
        public PaneHeader Header { get { return _header; } }
        public TextDocument Document { get { return Doc; } }
        public DocumentView OwnerView { get { return _view; } }
        public CompareStartGutter StartGutter { get { return _startGutter; } }
        public bool IsLeftSide { get { return _isLeft; } }
        public TextDocument Doc { get; private set; }
        public int LineCount { get { return _lineStarts.Length; } }
        public int CachedChars { get { return _cachedChars; } }
        public int CachedWords { get { return _cachedWords; } }
        public int FirstVisibleLineNumber { get { return FirstVisibleLogicalLine(); } }
        public bool SearchHighlightActive { get { return _searchMarks != null && _searchMarks.Count > 0; } }

        private Font CreateEditorFont()
        {
            string fam = _main.Config.FontName;
            float size = _main.Config.FontSize;
            try
            {
                if (!UiFonts.IsInstalled(fam)) fam = UiFonts.UiFamily;
                return new Font(fam, size, FontStyle.Regular, GraphicsUnit.Point);
            }
            catch
            {
                return new Font(UiFonts.UiFamily, 11f, FontStyle.Regular, GraphicsUnit.Point);
            }
        }

        private struct EditorState { public int SelStart, SelLen, FirstVisible; public bool Modified; }

        private EditorState CaptureEditorState()
        {
            int len = _rtb.TextLength;
            int s = Math.Max(0, Math.Min(len, _rtb.SelectionStart));
            int l = Math.Max(0, Math.Min(len - s, _rtb.SelectionLength));
            return new EditorState
            {
                SelStart = s, SelLen = l,
                FirstVisible = Native.GetFirstVisibleLine(_rtb.Handle),
                Modified = _rtb.Modified
            };
        }

        private void RestoreEditorState(EditorState st, int textLen)
        {
            try
            {
                int s = Math.Max(0, Math.Min(textLen, st.SelStart));
                int l = Math.Max(0, Math.Min(textLen - s, st.SelLen));
                _rtb.Select(s, l);
                IntPtr h = _rtb.Handle;
                int cur = Native.GetFirstVisibleLine(h);
                if (cur != st.FirstVisible) Native.ScrollLines(h, 0, st.FirstVisible - cur);
                _rtb.Modified = st.Modified;
            }
            catch { }
        }

        /// <summary>超长文本时 RichEdit 直接重排会卡顿：先清空、改设置、再以快速路径写回文本。</summary>
        private bool UseFastTextMode { get { return _rtb.TextLength > FastTextThreshold; } }

        public void ApplyFont()
        {
            Font old = _rtb.Font;
            Font nf = CreateEditorFont();
            if (UseFastTextMode)
            {
                string text = _rtb.Text;
                EditorState st = CaptureEditorState();
                _loading = true;
                _suppressTextChanged = true;
                try
                {
                    Native.SetWindowText(_rtb.Handle, "");
                    _hlFrom = _hlTo = 0;
                    _hlVersion = -1;
                    _rtb.Font = nf;
                    try { _rtb.ZoomFactor = 1f; } catch { }
                    Native.SetTextFast(_rtb.Handle, text);
                    RebuildLineStarts(text);
                    RestoreEditorState(st, text.Length);
                }
                finally { _loading = false; }
                if (old != null && old != nf) old.Dispose();
                SuppressTextChangedUntilIdle();
                UpdateHeader();
                PerformLayout();
                RefreshFormatting();
                return;
            }
            _rtb.Font = nf;
            try { _rtb.ZoomFactor = 1f; } catch { }
            if (old != null && old != nf) old.Dispose();
            PerformLayout();
            RefreshFormatting();
        }

        public void ApplyTextOptions()
        {
            var cfg = _main.Config;
            bool wrap = cfg.WordWrap;
            var bars = wrap ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.Both;
            if (UseFastTextMode)
            {
                string text = _rtb.Text;
                EditorState st = CaptureEditorState();
                _loading = true;
                _suppressTextChanged = true;
                try
                {
                    Native.SetWindowText(_rtb.Handle, "");
                    _hlFrom = _hlTo = 0;
                    _hlVersion = -1;
                    _rtb.WordWrap = wrap;
                    _rtb.ScrollBars = bars;
                    Native.SetTextFast(_rtb.Handle, text);
                    RebuildLineStarts(text);
                    RestoreEditorState(st, text.Length);
                }
                finally { _loading = false; }
                SuppressTextChangedUntilIdle();
                UpdateHeader();
                UpdateOverviewVisibility();
                // 重新写入文本会清除字符背景色：按视口补回当前可见区域的差异/搜索高亮
                RefreshFormatting();
                return;
            }
            _loading = true;
            try
            {
                _rtb.WordWrap = wrap;
                _rtb.ScrollBars = bars;
            }
            finally { _loading = false; }
            RebuildLineStarts();
            UpdateOverviewVisibility();
        }

        public void LoadContent(TextDocument doc, string normalizedText, bool modified)
        {
            string text = normalizedText ?? "";
            _loading = true;
            _suppressTextChanged = true;
            try
            {
                Doc = doc;
                _hlFrom = _hlTo = 0;
                _hlVersion = -1;
                Native.SetTextFast(_rtb.Handle, text);
                _rtb.Select(0, 0);
                try
                {
                    int first = Native.GetFirstVisibleLine(_rtb.Handle);
                    if (first != 0) Native.ScrollLines(_rtb.Handle, 0, -first);
                }
                catch { }
                _marks = null;
                _diff = null;
                _searchMarks = null;
                _searchCurrent = -1;
                Doc.IsModified = modified;
                _rtb.Modified = modified;
                RebuildLineStarts(text);
            }
            finally { _loading = false; }
            SuppressTextChangedUntilIdle();
            UpdateHeader();
            RefreshFormatting();
        }

        public new string Text
        {
            get { return _rtb.Text; }
        }

        public void MarkSaved()
        {
            if (Doc != null) Doc.IsModified = false;
            _rtb.Modified = false;
            UpdateHeader();
        }

        public void MarkModified()
        {
            if (Doc == null) return;
            Doc.IsModified = true;
            UpdateHeader();
        }

        public void UpdateHeader()
        {
            if (Doc == null) return;
            string info = Doc.Encoding.DisplayName + " · " + TextFileIO.NewlineDisplay(Doc.Newline) + (Doc.IsModified ? " · 已修改" : "");
            if (_compareStartLine > 0) info += " · 起点第" + (_compareStartLine + 1) + "行";
            _header.SetContent(Doc.TitlePath, info, Doc.IsModified);
        }

        public void SetActive(bool active)
        {
            _header.SetActive(active);
        }

        public void SetDiff(DiffResult diff, bool isLeft, int currentHunk)
        {
            _diff = diff;
            _isLeft = isLeft;
            _marks = diff == null ? null : (isLeft ? diff.LeftMarks : diff.RightMarks);
            _currentHunk = currentHunk;
            _overview.SetData(diff == null ? null : diff.Hunks, LineCount, isLeft, currentHunk);
            UpdateOverviewVisibility();
            RefreshFormatting();
        }

        public void SetCurrentHunk(int currentHunk)
        {
            _currentHunk = currentHunk;
            if (_diff != null) _overview.SetData(_diff.Hunks, LineCount, _isLeft, currentHunk);
            RefreshFormatting();
        }

        public void SetSearchMarks(List<SearchMatch> marks, int currentIndex)
        {
            _searchMarks = (marks != null && marks.Count > 0) ? marks : null;
            _searchCurrent = currentIndex;
            RefreshFormatting();
        }

        public void UpdateOverviewVisibility()
        {
            bool compare = _view != null && _view.IsCompare;
            _overviewVisible = compare && _main.Config.ShowOverview;
            if (_overview.Visible != _overviewVisible) _overview.Visible = _overviewVisible;
            bool showGutter = compare;
            if (_startGutter.Visible != showGutter) _startGutter.Visible = showGutter;
            PerformLayout();
        }

        public void ApplyTheme()
        {
            var p = Theme.Current;
            BackColor = p.WindowBg;
            _rtb.BackColor = p.EditorBg;
            _rtb.ForeColor = p.EditorFg;
            _header.ApplyTheme();
            _startGutter.NotifyStateChanged();
            RefreshFormatting();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int w = ClientSize.Width, h = ClientSize.Height;
            int headerH = _header.Height;
            int ovW = _overviewVisible ? _overview.Width : 0;
            int gutW = _startGutter.Visible ? _startGutter.Width : 0;
            int bodyH = Math.Max(0, h - headerH);
            _header.SetBounds(0, 0, w, headerH);
            _overview.SetBounds(w - ovW, headerH, ovW, bodyH);
            if (_startGutter.Visible) _startGutter.SetBounds(0, headerH, gutW, bodyH);
            _rtb.SetBounds(gutW, headerH, Math.Max(0, w - ovW - gutW), bodyH);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Current.Border)) e.Graphics.DrawLine(pen, 0, 0, 0, Height);
        }

        public void FocusEditor()
        {
            if (!_rtb.Focused) _rtb.Focus();
        }

        // ------------------------------------------------------------------
        // 行索引与统计
        // ------------------------------------------------------------------
        private void RebuildLineStarts()
        {
            RebuildLineStarts(_rtb.Text);
        }

        /// <summary>按给定文本重建行索引与字符/字数统计（编辑后或因未预计算时使用）。</summary>
        private void RebuildLineStarts(string text)
        {
            var idx = TextIndex.Build(text);
            _lineStarts = idx.LineStarts;
            if (idx.Chars != _cachedChars || idx.Words != _cachedWords)
            {
                _cachedChars = idx.Chars;
                _cachedWords = idx.Words;
                _cachedStatsText = null;
            }
        }

        public string StatsText
        {
            get
            {
                if (_cachedStatsText == null)
                    _cachedStatsText = "字符 " + Gfx.FormatNumber(_cachedChars) + "　字数 " + Gfx.FormatNumber(_cachedWords);
                return _cachedStatsText;
            }
        }

        public void GetCaretLineCol(out int line, out int col)
        {
            int pos = _rtb.SelectionStart;
            if (pos < 0) pos = 0;
            int lo = 0, hi = _lineStarts.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_lineStarts[mid] <= pos) lo = mid; else hi = mid - 1;
            }
            line = lo;
            col = pos - _lineStarts[lo];
        }

        public int LineFromCharIndexFast(int charIndex)
        {
            if (charIndex < 0) charIndex = 0;
            int lo = 0, hi = _lineStarts.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_lineStarts[mid] <= charIndex) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        public int LineStart(int line)
        {
            if (line < 0) line = 0;
            if (line >= _lineStarts.Length) line = _lineStarts.Length - 1;
            return _lineStarts[line];
        }

        public int LineLength(int line)
        {
            if (line < 0 || line >= _lineStarts.Length) return 0;
            int start = _lineStarts[line];
            int end = line + 1 < _lineStarts.Length ? _lineStarts[line + 1] - 1 : _rtb.TextLength;
            return Math.Max(0, end - start);
        }

        // ------------------------------------------------------------------
        // 事件
        // ------------------------------------------------------------------
        /// <summary>忽略 RichTextBox 因程序化改文本/改格式（如设置高亮背景色）而补发的 TextChanged，直到消息队列空闲。</summary>
        private void SuppressTextChangedUntilIdle()
        {
            _suppressTextChanged = true;
            int gen = ++_suppressTextGen;
            if (_rtb == null || !_rtb.IsHandleCreated) return; // 尚未建句柄：等 HandleCreated 时再解除
            try
            {
                _rtb.BeginInvoke((Action)(() =>
                {
                    if (gen == _suppressTextGen) _suppressTextChanged = false;
                }));
            }
            catch
            {
                if (gen == _suppressTextGen) _suppressTextChanged = false;
            }
        }

        private void OnRtbTextChanged(object sender, EventArgs e)
        {
            if (_loading || _formatting || _suppressTextChanged) return;
            RebuildLineStarts();
            if (Doc != null) Doc.IsModified = true;
            UpdateHeader();
            if (_view != null) _view.OnPaneTextChanged(this);
            _main.OnPaneEdited(this);
        }

        private void OnRtbSelectionChanged(object sender, EventArgs e)
        {
            if (_loading || _formatting) return;
            _main.UpdateStatusAndUi();
        }

        // ------------------------------------------------------------------
        // 高亮渲染
        // ------------------------------------------------------------------
        private Color LineColor(LineDiffKind kind, bool current)
        {
            var p = Theme.Current;
            if (kind == LineDiffKind.OnlyLeft) return current ? p.DiffOnlyLeftBgCur : p.DiffOnlyLeftBg;
            if (kind == LineDiffKind.OnlyRight) return current ? p.DiffOnlyRightBgCur : p.DiffOnlyRightBg;
            if (kind == LineDiffKind.Modified) return current ? p.DiffModifiedBgCur : p.DiffModifiedBg;
            return p.EditorBg;
        }

        private Color FragColor(LineDiffKind kind, bool current)
        {
            var p = Theme.Current;
            if (kind == LineDiffKind.OnlyLeft) return current ? p.DiffOnlyLeftFragCur : p.DiffOnlyLeftFrag;
            if (kind == LineDiffKind.OnlyRight) return current ? p.DiffOnlyRightFragCur : p.DiffOnlyRightFrag;
            if (kind == LineDiffKind.Modified) return current ? p.DiffModifiedFragCur : p.DiffModifiedFrag;
            return p.EditorBg;
        }

        private bool HasHighlightData
        {
            get { return (_marks != null && _marks.Length > 0) || (_searchMarks != null && _searchMarks.Count > 0); }
        }

        /// <summary>高亮数据（差异/当前差异/搜索/主题/字体）变化：使旧着色失效，仅重新着色当前可见区域（视口 + 少量缓冲行）。
        /// 不再对全文逐行调用 EM_SETCHARFORMAT，超长文本（30 万行差异）也只需处理屏幕上的几十行。</summary>
        public void RefreshFormatting()
        {
            if (_rtb == null || _rtb.IsDisposed) return;
            _fmtVersion++;
            if (!HasHighlightData)
            {
                if (_hlFrom < _hlTo) ClearAppliedHighlight();
                _hlVersion = _fmtVersion;
                _hlFrom = _hlTo = 0;
                if (_rtb.IsHandleCreated) _rtb.Invalidate();
                return;
            }
            if (!_rtb.IsHandleCreated) return;
            // 下一次 WM_PAINT 前由 OnEditorBeforePaint 按新版本重绘视口；隐藏的标签页等到显示时再着色
            _rtb.Invalidate();
        }

        /// <summary>RichEdit 绘制前回调：只在“版本变化”或“滚动露出新行”时补充着色，其余绘制零开销。</summary>
        private void OnEditorBeforePaint()
        {
            if (_loading || _bulk || _formatting || _rtb == null || _rtb.IsDisposed) return;
            if (_hlVersion != _fmtVersion)
            {
                if (!HasHighlightData) { _hlVersion = _fmtVersion; _hlFrom = _hlTo = 0; return; }
                ApplyViewportFormatting();
                return;
            }
            if (_hlFrom >= _hlTo) return;
            int wTop, wBottom;
            if (ComputeViewportWindow(out wTop, out wBottom) && (wTop < _hlFrom || wBottom > _hlTo))
                ApplyViewportFormatting();
        }

        /// <summary>计算当前需要着色的逻辑行区间（可见行上下各外扩缓冲行，滚动一屏内不用重新着色）。</summary>
        private bool ComputeViewportWindow(out int wTop, out int wBottom)
        {
            wTop = 0; wBottom = 0;
            if (_rtb == null || _rtb.IsDisposed || !_rtb.IsHandleCreated) return false;
            int hgt = _rtb.ClientSize.Height;
            int lc = _lineStarts.Length;
            if (hgt <= 0 || lc <= 0) return false;
            IntPtr h = _rtb.Handle;
            int len = _rtb.TextLength;
            if (len <= 0 || _lineStarts[lc - 1] > len) return false; // 行索引与当前文本不符（等待文本事件重建）
            int firstPhys = Native.GetFirstVisibleLine(h);
            int lineH = Math.Max(1, EditorLineHeight(h, firstPhys));
            int visRows = Math.Max(1, (hgt + lineH - 1) / lineH);
            int vTop = LogicalLineAtPhysicalRow(h, firstPhys);
            int vBottom = LogicalLineAtPhysicalRow(h, firstPhys + visRows);
            int margin = Math.Min(40, Math.Max(6, visRows / 2));
            wTop = Math.Max(0, vTop - margin);
            wBottom = Math.Min(lc, vBottom + 1 + margin);
            return wBottom > wTop;
        }

        private int LogicalLineAtPhysicalRow(IntPtr h, int phys)
        {
            int lo = 0, hi = _lineStarts.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                int pm = Native.GetPhysicalLineFromChar(h, _lineStarts[mid]);
                if (pm <= phys) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>把当前视口区间内尚未着色的行补上背景色：版本变化时先清掉旧着色区间再整窗着色。</summary>
        private void ApplyViewportFormatting()
        {
            int wTop, wBottom;
            if (!ComputeViewportWindow(out wTop, out wBottom))
            {
                _hlVersion = _fmtVersion;
                return;
            }
            int lc = _lineStarts.Length;
            int len = _rtb.TextLength;
            bool versionChanged = _hlVersion != _fmtVersion;
            bool reset = versionChanged || _hlFrom >= _hlTo || wBottom < _hlFrom || wTop > _hlTo;
            _hlVersion = _fmtVersion;
            var ops = new List<FmtSpan>(64);
            if (reset)
            {
                if (_hlFrom < _hlTo)
                {
                    // 旧着色区间恢复为编辑区底色（旧数据/旧主题/旧当前差异下可能整段残留）
                    int oa = Math.Max(0, Math.Min(_hlFrom, lc));
                    int ob = Math.Max(oa, Math.Min(_hlTo, lc));
                    int ca = oa < lc ? _lineStarts[oa] : len;
                    int cb = ob < lc ? _lineStarts[ob] : len;
                    if (ca > len) ca = len;
                    if (cb > len) cb = len;
                    if (cb > ca) AddFmtSpan(ops, ca, cb - ca, Theme.Current.EditorBg);
                }
                int nf = wTop, nt = wBottom;
                _hlFrom = nf; _hlTo = nt;
                CollectRangeOps(ops, nf, nt, lc, len);
            }
            else
            {
                int oldFrom = _hlFrom, oldTo = _hlTo;
                if (wTop < oldFrom)
                {
                    CollectRangeOps(ops, wTop, oldFrom, lc, len);
                    _hlFrom = wTop;
                }
                if (wBottom > oldTo)
                {
                    int nf = Math.Max(oldTo, _hlFrom);
                    if (nf < wBottom) CollectRangeOps(ops, nf, wBottom, lc, len);
                    _hlTo = wBottom;
                }
                if (ops.Count == 0) return;
            }
            ExecuteFmtOps(ops);
            if (Diag.Enabled) Diag.Log("vp fmt win=[" + _hlFrom + "," + _hlTo + ") top=" + wTop + " bottom=" + wBottom + " ops=" + ops.Count);
        }

        private void ClearAppliedHighlight()
        {
            int oldFrom = _hlFrom, oldTo = _hlTo;
            _hlFrom = _hlTo = 0;
            if (oldFrom >= oldTo || _rtb == null || _rtb.IsDisposed || !_rtb.IsHandleCreated) return;
            int len = _rtb.TextLength;
            int lc = _lineStarts.Length;
            int a = Math.Max(0, Math.Min(oldFrom, lc));
            int b = Math.Max(a, Math.Min(oldTo, lc));
            int ca = a < lc ? _lineStarts[a] : len;
            int cb = b < lc ? _lineStarts[b] : len;
            if (ca > len) ca = len;
            if (cb > len) cb = len;
            if (cb <= ca) return;
            var ops = new List<FmtSpan>(1) { new FmtSpan { Start = ca, Length = cb - ca, Color = Theme.Current.EditorBg } };
            ExecuteFmtOps(ops);
        }

        private static void AddFmtSpan(List<FmtSpan> ops, int start, int length, Color c)
        {
            if (length <= 0) return;
            if (ops.Count > 0)
            {
                var last = ops[ops.Count - 1];
                if (last.Start + last.Length == start && last.Color.ToArgb() == c.ToArgb())
                {
                    last.Length += length;
                    ops[ops.Count - 1] = last;
                    return;
                }
            }
            ops.Add(new FmtSpan { Start = start, Length = length, Color = c });
        }

        /// <summary>收集逻辑行区间 [a, b) 的着色操作：行背景（相邻同色合并）→ 修改行字符级片段 → 搜索命中。</summary>
        private void CollectRangeOps(List<FmtSpan> ops, int a, int b, int lc, int len)
        {
            if (a < 0) a = 0;
            if (b > lc) b = lc;
            if (b <= a) return;
            var p = Theme.Current;
            if (_marks != null && _marks.Length > 0)
            {
                int mEnd = Math.Min(b, _marks.Length);
                for (int i = a; i < mEnd; i++)
                {
                    var mk = _marks[i];
                    if (mk == null || mk.Kind == LineDiffKind.None) continue;
                    int start = _lineStarts[i];
                    int end = (i + 1 < lc) ? _lineStarts[i + 1] : len;
                    if (end > len) end = len;
                    if (end <= start) continue;
                    AddFmtSpan(ops, start, end - start, LineColor(mk.Kind, mk.Hunk == _currentHunk));
                }
                for (int i = a; i < mEnd; i++)
                {
                    var mk = _marks[i];
                    if (mk == null || mk.Kind != LineDiffKind.Modified || mk.Fragments == null) continue;
                    int lineStart = _lineStarts[i];
                    int lineEnd = (i + 1 < lc) ? _lineStarts[i + 1] : len;
                    if (lineEnd > len) lineEnd = len;
                    Color fc = FragColor(LineDiffKind.Modified, mk.Hunk == _currentHunk);
                    for (int f = 0; f < mk.Fragments.Length; f++)
                    {
                        var fr = mk.Fragments[f];
                        if (fr.Length <= 0) continue;
                        int s = lineStart + fr.Start;
                        if (s < lineStart || s + fr.Length > len) continue;
                        int se = Math.Min(s + fr.Length, lineEnd);
                        if (se <= s) continue;
                        AddFmtSpan(ops, s, se - s, fc);
                    }
                }
            }
            if (_searchMarks != null && _searchMarks.Count > 0)
            {
                int charA = _lineStarts[a];
                int charB = b < lc ? _lineStarts[b] : len;
                if (charB > len) charB = len;
                int count = Math.Min(_searchMarks.Count, 4000);
                for (int i = 0; i < count; i++)
                {
                    var m = _searchMarks[i];
                    if (m.Length <= 0 || m.Start >= charB || m.Start + m.Length <= charA) continue;
                    int s = Math.Max(charA, m.Start);
                    int e = Math.Min(charB, m.Start + m.Length);
                    if (e <= s) continue;
                    AddFmtSpan(ops, s, e - s, i == _searchCurrent ? p.SearchCurrentBg : p.SearchAllBg);
                }
            }
        }

        /// <summary>批量执行“选定区间 → 设置背景色”：暂停重绘并保持选区与滚动位置不变。</summary>
        private void ExecuteFmtOps(List<FmtSpan> ops)
        {
            if (ops == null || ops.Count == 0) return;
            if (_rtb == null || _rtb.IsDisposed || !_rtb.IsHandleCreated) return;
            IntPtr h = _rtb.Handle;
            int len = _rtb.TextLength;
            int selStart = _rtb.SelectionStart, selLen = _rtb.SelectionLength;
            int firstVis = Native.GetFirstVisibleLine(h);
            bool wasFormatting = _formatting;
            _formatting = true;
            Native.SendMessage(h, Native.WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                for (int i = 0; i < ops.Count; i++)
                {
                    var s = ops[i];
                    if (s.Length <= 0) continue;
                    Native.SetRangeBackColor(h, s.Start, s.Length, s.Color);
                }
            }
            catch { }
            finally
            {
                int s0 = Math.Max(0, Math.Min(len, selStart));
                int s1 = Math.Max(s0, Math.Min(len, s0 + Math.Max(0, selLen)));
                try { Native.SetSelectionRange(h, s0, s1); } catch { }
                int nowFirst = Native.GetFirstVisibleLine(h);
                if (nowFirst != firstVis) Native.ScrollLines(h, 0, firstVis - nowFirst);
                Native.SendMessage(h, Native.WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                _rtb.Invalidate();
                _formatting = wasFormatting;
                // 设置字符背景色会让 RichEdit 补发 TextChanged，忽略之，避免被误判为“用户修改”
                SuppressTextChangedUntilIdle();
            }
        }

        // ------------------------------------------------------------------
        // 滚动定位
        // ------------------------------------------------------------------
        public void ScrollToLine(int line, bool contextAbove, bool moveCaret)
        {
            if (_rtb.IsDisposed) return;
            int lc = _lineStarts.Length;
            if (line < 0) line = 0;
            if (line >= lc) line = lc - 1;
            int charIdx = _lineStarts[line];
            IntPtr h = _rtb.Handle;
            int phys = Native.GetPhysicalLineFromChar(h, charIdx);
            int first = Native.GetFirstVisibleLine(h);
            int lineH = Math.Max(1, _rtb.Font.Height);
            int vis = Math.Max(1, _rtb.ClientSize.Height / lineH);
            int margin = contextAbove ? Math.Min(vis / 3, Math.Max(0, vis / 4)) : 0;
            int delta = phys - first - margin;
            if (delta != 0) Native.ScrollLines(h, 0, delta);
            if (moveCaret)
            {
                _rtb.Select(charIdx, 0);
            }
        }

        public void ScrollTopToLine(int line)
        {
            if (_rtb.IsDisposed) return;
            int lc = _lineStarts.Length;
            if (line < 0) line = 0;
            if (line >= lc) line = lc - 1;
            IntPtr h = _rtb.Handle;
            int phys = Native.GetPhysicalLineFromChar(h, _lineStarts[line]);
            int first = Native.GetFirstVisibleLine(h);
            if (phys != first) Native.ScrollLines(h, 0, phys - first);
        }

        // ------------------------------------------------------------------
        // 对比起始点滑钮支持
        // ------------------------------------------------------------------
        public int CompareStartLine { get { return _compareStartLine; } }
        public int CaretLine
        {
            get { int line, col; GetCaretLineCol(out line, out col); return line; }
        }
        public int EditorViewportHeight { get { return _rtb.IsDisposed ? 0 : _rtb.ClientSize.Height; } }
        public int FirstVisiblePhysicalRow { get { return _rtb.IsDisposed ? 0 : Native.GetFirstVisibleLine(_rtb.Handle); } }
        public int LineHeightNow
        {
            get
            {
                if (_rtb.IsDisposed) return 16;
                try { return EditorLineHeight(_rtb.Handle, Native.GetFirstVisibleLine(_rtb.Handle)); }
                catch { return 16; }
            }
        }

        /// <summary>滑钮固定在编辑区上方 1/4 处的 Y 坐标（相对编辑区顶部）。</summary>
        public int StartKnobY
        {
            get
            {
                int h = _rtb.ClientSize.Height;
                if (h <= 0) return 0;
                int half = Ui.Px(12);
                if (h < half * 2 + 2) return h / 2;
                int y = (int)Math.Round(h * 0.25f);
                return Math.Max(half, Math.Min(h - half, y));
            }
        }

        public void SetCompareStartLine(int line)
        {
            int v = Math.Max(0, line);
            if (_compareStartLine == v)
            {
                if (_startGutter != null) _startGutter.NotifyStateChanged();
                return;
            }
            _compareStartLine = v;
            if (_startGutter != null) _startGutter.NotifyStateChanged();
            UpdateHeader();
        }

        public void ScrollByPhysicalLines(int delta)
        {
            if (_rtb.IsDisposed || delta == 0) return;
            Native.ScrollLines(_rtb.Handle, 0, delta);
        }

        /// <summary>移动文本光标到指定逻辑行开头（拖动滑钮时用于预览起始行）。</summary>
        public void PreviewCompareStartLine(int line)
        {
            if (_rtb.IsDisposed) return;
            if (_lineStarts == null || _lineStarts.Length == 0) RebuildLineStarts();
            if (line < 0) line = 0;
            if (line >= _lineStarts.Length) line = _lineStarts.Length - 1;
            try { _rtb.Select(_lineStarts[line], 0); } catch { }
        }

        private int GetCharY(int charIndex, out bool ok)
        {
            var pt = new Native.Point32();
            IntPtr r = Native.SendMessage(_rtb.Handle, Native.EM_POSFROMCHAR, (IntPtr)charIndex, ref pt);
            ok = r != (IntPtr)(-1);
            return pt.Y;
        }

        private int EditorLineHeight(IntPtr h, int firstVisiblePhys)
        {
            try
            {
                int ci0 = Native.GetLineIndex(h, firstVisiblePhys);
                int ci1 = Native.GetLineIndex(h, firstVisiblePhys + 1);
                if (ci0 >= 0 && ci1 > ci0)
                {
                    bool ok0, ok1;
                    int y0 = GetCharY(ci0, out ok0);
                    int y1 = GetCharY(ci1, out ok1);
                    if (ok0 && ok1 && y1 > y0 && y1 - y0 < 400) return y1 - y0;
                }
            }
            catch { }
            try { return Math.Max(1, (int)Math.Round(_rtb.Font.GetHeight())); }
            catch { return Math.Max(1, _rtb.Font.Height); }
        }

        /// <summary>编辑区坐标 y 处（相对编辑区顶部）对应的逻辑行号。</summary>
        public int LineAtClientY(int y)
        {
            if (_rtb.IsDisposed) return 0;
            if (_lineStarts == null || _lineStarts.Length == 0) RebuildLineStarts();
            if (_lineStarts.Length <= 1) return 0;
            IntPtr h = _rtb.Handle;
            int first = Native.GetFirstVisibleLine(h);
            int lineH = EditorLineHeight(h, first);
            int y0 = 0;
            int ciFirst = Native.GetLineIndex(h, first);
            if (ciFirst >= 0)
            {
                bool ok; int yy = GetCharY(ciFirst, out ok);
                if (ok) y0 = yy;
            }
            int phys = first + (int)Math.Floor((y - y0) / (double)lineH);
            if (phys < 0) phys = 0;
            int lo = 0, hi = _lineStarts.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                int pm = Native.GetPhysicalLineFromChar(h, _lineStarts[mid]);
                if (pm <= phys) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>滚动编辑区，使指定逻辑行的中心尽量落在滑钮所在的 1/4 高度处。</summary>
        public void AlignLineToKnob(int line, bool moveCaret)
        {
            if (_rtb.IsDisposed) return;
            if (_lineStarts == null || _lineStarts.Length == 0) RebuildLineStarts();
            if (line < 0) line = 0;
            if (line >= _lineStarts.Length) line = _lineStarts.Length - 1;
            IntPtr h = _rtb.Handle;
            int knobY = StartKnobY;
            int phys = Native.GetPhysicalLineFromChar(h, _lineStarts[line]);
            int first = Native.GetFirstVisibleLine(h);
            int lineH = EditorLineHeight(h, first);
            int targetRow = (int)Math.Round((knobY - lineH * 0.5) / (double)lineH);
            if (targetRow < 0) targetRow = 0;
            int wanted = Math.Max(0, phys - targetRow);
            int delta = wanted - first;
            if (delta != 0) Native.ScrollLines(h, 0, delta);
            for (int i = 0; i < 3; i++)
            {
                int got = LineAtClientY(knobY);
                if (got == line) break;
                int step = got < line ? 1 : -1;
                int before = Native.GetFirstVisibleLine(h);
                Native.ScrollLines(h, 0, step);
                if (Native.GetFirstVisibleLine(h) == before) break;
            }
            if (moveCaret)
            {
                try { _rtb.Select(_lineStarts[line], 0); } catch { }
            }
        }

        private int FirstVisibleLogicalLine()
        {
            if (_rtb.IsDisposed) return 0;
            IntPtr h = _rtb.Handle;
            int phys = Native.GetFirstVisibleLine(h);
            int ci = Native.GetLineIndex(h, phys);
            if (ci < 0) return 0;
            if (ci >= _rtb.TextLength) ci = Math.Max(0, _rtb.TextLength - 1);
            return LineFromCharIndexFast(ci);
        }

        public void ScrollCaretIntoView()
        {
            if (!_rtb.IsDisposed) _rtb.ScrollToCaret();
        }

        /// <summary>把当前选区扩展到整行：返回覆盖选区首行到末行的字符区间 [startChar, endChar)。</summary>
        public void GetSelectionLineSpan(out int startChar, out int endChar)
        {
            int len = _rtb.TextLength;
            int s = Math.Max(0, Math.Min(len, _rtb.SelectionStart));
            int e = Math.Max(s, Math.Min(len, s + _rtb.SelectionLength));
            if (_lineStarts == null || _lineStarts.Length == 0) RebuildLineStarts();
            int first = LineFromCharIndexFast(s);
            int last = e > s ? LineFromCharIndexFast(e - 1) : first;
            startChar = _lineStarts[first];
            endChar = (last + 1 < _lineStarts.Length) ? _lineStarts[last + 1] : len;
        }

        public void SelectRange(int start, int length)
        {
            if (_rtb.IsDisposed) return;
            int len = _rtb.TextLength;
            if (start < 0) start = 0;
            if (start > len) start = len;
            if (length < 0) length = 0;
            if (start + length > len) length = len - start;
            _rtb.Select(start, length);
        }

        public void ReplaceSelection(string text)
        {
            _rtb.SelectedText = text ?? "";
        }

        private bool _bulk;

        /// <summary>批量编辑（如全部替换）开始：暂停重绘与逐次通知，结束后统一刷新。</summary>
        public void BeginBulkUpdate()
        {
            _bulk = true;
            _loading = true;
            Native.SendMessage(_rtb.Handle, Native.WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        }

        public void EndBulkUpdate()
        {
            if (!_bulk) return;
            _bulk = false;
            _loading = false;
            Native.SendMessage(_rtb.Handle, Native.WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            RebuildLineStarts();
            if (Doc != null) Doc.IsModified = true;
            UpdateHeader();
            _rtb.Invalidate();
            if (_view != null) _view.OnPaneTextChanged(this);
        }
    }
}
