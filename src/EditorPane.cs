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

    /// <summary>RichEdit 子类：绘制前回调用于视口高亮着色；处理消息后若首可见行变化则通知宿主（同步滚动）。</summary>
    internal sealed class EditorRichBox : RichTextBox
    {
        public Action BeforePaint;
        public Action ScrollChanged;

        private static bool MayScroll(int msg)
        {
            return msg == Native.WM_VSCROLL || msg == Native.WM_HSCROLL || msg == Native.WM_MOUSEWHEEL
                || msg == 0x0100 || msg == 0x0101 || msg == 0x0102 // WM_KEYDOWN / WM_KEYUP / WM_CHAR
                || msg == 0x0005 // WM_SIZE
                || msg == Native.EM_LINESCROLL || msg == 0x00B5 || msg == Native.EM_SCROLLCARET
                || msg == 0x0201 || msg == 0x0202 // WM_LBUTTONDOWN / WM_LBUTTONUP
                || msg == 0x0203 // WM_LBUTTONDBLCLK
                || msg == 0x0007; // WM_SETFOCUS：获得焦点时 RichEdit 可能把光标所在行滚入视野
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x000F /* WM_PAINT */ && BeforePaint != null && !IsDisposed)
            {
                try { BeforePaint(); } catch { }
            }
            bool watch = ScrollChanged != null && IsHandleCreated && MayScroll(m.Msg);
            int before = watch ? Native.GetFirstVisibleLine(Handle) : 0;
            base.WndProc(ref m);
            if (watch && !IsDisposed && IsHandleCreated)
            {
                int after = Native.GetFirstVisibleLine(Handle);
                if (after != before)
                {
                    try { ScrollChanged(); } catch { }
                }
            }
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
        private int[] _lineStarts = new int[] { 0 };
        private int _compareStartLine;
        private int _suppressScrollNotify; // 程序主动滚动期间不触发“用户滚动 → 同步另一侧”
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
            box.ScrollChanged = OnEditorScrollChanged;
            _rtb = box;
            _rtb.TextChanged += OnRtbTextChanged;
            _rtb.SelectionChanged += OnRtbSelectionChanged;
            _rtb.Enter += (s, e) => { _main.SetActivePane(this); };
            _rtb.MouseDown += (s, e) => { _main.SetActivePane(this); };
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
            PerformLayout();
        }

        public void ApplyTheme()
        {
            var p = Theme.Current;
            BackColor = p.WindowBg;
            _rtb.BackColor = p.EditorBg;
            _rtb.ForeColor = p.EditorFg;
            _header.ApplyTheme();
            RefreshFormatting();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int w = ClientSize.Width, h = ClientSize.Height;
            int headerH = _header.Height;
            int ovW = _overviewVisible ? _overview.Width : 0;
            int bodyH = Math.Max(0, h - headerH);
            _header.SetBounds(0, 0, w, headerH);
            _overview.SetBounds(w - ovW, headerH, ovW, bodyH);
            _rtb.SetBounds(0, headerH, Math.Max(0, w - ovW), bodyH);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Current.Border)) e.Graphics.DrawLine(pen, 0, 0, 0, Height);
        }

        public bool IsBusy { get { return _loading || _formatting; } }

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
        // 滚动定位与对比起点对齐
        // ------------------------------------------------------------------
        /// <summary>程序主动滚动（不触发“用户滚动 → 同步另一侧”回调）。</summary>
        private void ProgrammaticScroll(IntPtr h, int delta)
        {
            if (delta == 0) return;
            _suppressScrollNotify++;
            try { Native.ScrollLines(h, 0, delta); }
            finally { _suppressScrollNotify--; }
        }

        /// <summary>编辑区首可见行发生变化时由 EditorRichBox 回调：只有用户滚动/自动滚动才同步另一侧。</summary>
        private void OnEditorScrollChanged()
        {
            if (_rtb == null || _rtb.IsDisposed || _loading || _formatting || _suppressScrollNotify > 0) return;
            var v = _view;
            if (v != null) v.OnPaneScrolled(this);
        }

        public int CompareStartLine { get { return _compareStartLine; } }
        public int CaretLine
        {
            get { int line, col; GetCaretLineCol(out line, out col); return line; }
        }

        /// <summary>编辑区上方约 1/4 高度处的 Y 坐标（相对编辑区顶部）：设为对比起始点的行会停在这里，便于对照前后文。</summary>
        public int QuarterY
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
            if (_compareStartLine == v) return;
            _compareStartLine = v;
            UpdateHeader();
        }

        /// <summary>某逻辑行在编辑区中的物理行号（自动换行时一个逻辑行可能占多个物理行）。</summary>
        public int PhysicalRowOfLogicalLine(int line)
        {
            if (_rtb.IsDisposed) return 0;
            if (_lineStarts == null || _lineStarts.Length == 0) RebuildLineStarts();
            if (line < 0) line = 0;
            if (line >= _lineStarts.Length) line = _lineStarts.Length - 1;
            return Native.GetPhysicalLineFromChar(_rtb.Handle, _lineStarts[line]);
        }

        /// <summary>当前首个可见物理行号。</summary>
        public int FirstVisiblePhysicalRow
        {
            get { return _rtb.IsDisposed ? 0 : Native.GetFirstVisibleLine(_rtb.Handle); }
        }

        /// <summary>首个可见物理行位于其所属逻辑行的第几个换行子行（行首或未换行时为 0）。</summary>
        public int TopSubRow
        {
            get
            {
                if (_rtb.IsDisposed) return 0;
                int top = FirstVisibleLineNumber;
                int sub = FirstVisiblePhysicalRow - PhysicalRowOfLogicalLine(top);
                return sub > 0 ? sub : 0;
            }
        }

        /// <summary>某逻辑行在编辑区中占用的物理行数（自动换行后至少 1 行）。</summary>
        public int PhysicalRowsOfLogicalLine(int line)
        {
            if (_rtb.IsDisposed) return 1;
            if (_lineStarts == null || _lineStarts.Length == 0) RebuildLineStarts();
            if (line < 0) line = 0;
            if (line >= _lineStarts.Length) line = _lineStarts.Length - 1;
            IntPtr h = _rtb.Handle;
            int start = Native.GetPhysicalLineFromChar(h, _lineStarts[line]);
            int end = line + 1 < _lineStarts.Length
                ? Native.GetPhysicalLineFromChar(h, _lineStarts[line + 1])
                : Native.GetLineCount(h);
            return Math.Max(1, end - start);
        }

        /// <summary>把首个可见位置滚动到指定物理行（程序主动滚动，不触发同步回调；自动换行时 RichEdit 的 EM_LINESCROLL 偶尔会多滚一行，这里回读校正）。</summary>
        public void ScrollFirstVisiblePhysicalRow(int physRow)
        {
            if (_rtb.IsDisposed) return;
            if (physRow < 0) physRow = 0;
            IntPtr h = _rtb.Handle;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                int cur = Native.GetFirstVisibleLine(h);
                if (cur == physRow) return;
                ProgrammaticScroll(h, physRow - cur);
            }
        }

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
            _suppressScrollNotify++;
            try
            {
                if (delta != 0) Native.ScrollLines(h, 0, delta);
                if (moveCaret) _rtb.Select(charIdx, 0);
            }
            finally { _suppressScrollNotify--; }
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
            if (phys != first) ProgrammaticScroll(h, phys - first);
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

        /// <summary>上方约 1/4 高度处对应的“距编辑区顶部物理行数”（左右窗格据此把起点行摆在同一高度）。</summary>
        public int QuarterLeadRows
        {
            get
            {
                if (_rtb.IsDisposed) return 0;
                IntPtr h = _rtb.Handle;
                int first = Native.GetFirstVisibleLine(h);
                int lineH = EditorLineHeight(h, first);
                int targetRow = (int)Math.Round((QuarterY - lineH * 0.5) / (double)lineH);
                return Math.Max(0, targetRow);
            }
        }

        /// <summary>滚动编辑区，使指定逻辑行的中心尽量落在窗口上方约 1/4 高度处。</summary>
        public void AlignLineToQuarter(int line)
        {
            AlignLineToLead(line, QuarterLeadRows);
        }

        /// <summary>
        /// 滚动编辑区，使指定逻辑行的中心落在距顶部 leadRows 个物理行处（不超过 1/4 处的高度）。
        /// 当起点上方行数不足（如起点是第 1 行）时 leadRows 会取更小的值，使左右两窗格的起点行仍处于同一水平高度。
        /// </summary>
        public void AlignLineToLead(int line, int leadRows)
        {
            if (_rtb.IsDisposed) return;
            if (_lineStarts == null || _lineStarts.Length == 0) RebuildLineStarts();
            if (line < 0) line = 0;
            if (line >= _lineStarts.Length) line = _lineStarts.Length - 1;
            IntPtr h = _rtb.Handle;
            int quarterY = QuarterY;
            int phys = Native.GetPhysicalLineFromChar(h, _lineStarts[line]);
            int first = Native.GetFirstVisibleLine(h);
            int lineH = EditorLineHeight(h, first);
            int targetRow = (int)Math.Round((quarterY - lineH * 0.5) / (double)lineH);
            if (targetRow < 0) targetRow = 0;
            if (leadRows < 0) leadRows = 0;
            if (leadRows > targetRow) leadRows = targetRow;
            int wanted = Math.Max(0, phys - leadRows);
            int checkY = leadRows >= targetRow
                ? quarterY
                : Math.Max(0, Math.Min(_rtb.ClientSize.Height - 1, (int)Math.Round((leadRows + 0.5) * lineH)));
            _suppressScrollNotify++;
            try
            {
                int delta = wanted - first;
                if (delta != 0) Native.ScrollLines(h, 0, delta);
                for (int i = 0; i < 3; i++)
                {
                    int got = LineAtClientY(checkY);
                    if (got == line) break;
                    int step = got < line ? 1 : -1;
                    int before = Native.GetFirstVisibleLine(h);
                    Native.ScrollLines(h, 0, step);
                    if (Native.GetFirstVisibleLine(h) == before) break;
                }
            }
            finally { _suppressScrollNotify--; }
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
