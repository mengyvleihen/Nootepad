using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>一个标签页的内容：单窗格时只显示一个编辑器，双窗格时左右并排并自动对比。</summary>
    public sealed class DocumentView : Control
    {
        private const int DiffDebounceMs = 260;
        private const int SplitterLogicalWidth = 5;
        private const float DefaultSplitRatio = 0.5f;

        private readonly MainForm _main;
        private readonly SplitterTools _splitTools;
        private readonly CompareFuzzBar _fuzzBar;
        private EditorPane _left;
        private EditorPane _right; // null 表示当前为单窗格
        private EditorPane _active;
        private DiffResult _diff;
        private int _currentHunk = -1;
        private int _diffGen;
        private CancellationTokenSource _diffCts;
        private bool _diffPending;
        private bool _disposed;
        private float _splitRatio = 0.5f;
        private bool _draggingSplit;
        private bool _hoverSplit;
        private bool _syncingScroll;
        private EditorPane _syncAnchorPane; // 最近一次由用户滚动/编辑/设起点的窗格：差异重算完成后以它为基准重新对齐另一侧
        private System.Windows.Forms.Timer _syncWatchTimer; // 轮询兜底：捕捉滚轮/拖动滚动条/焦点切换等任何来源的首可见行变化
        private bool _watchBusy;
        private int _watchLPhys = -1, _watchRPhys = -1, _watchLSub, _watchRSub;
        private int _leftStartLine;   // 对比起点（0 基，起点之前不参与对比）
        private int _rightStartLine;

        public DocumentView(MainForm main, TextDocument leftDoc, string leftText, bool leftModified,
            TextDocument rightDoc = null, string rightText = null, bool rightModified = false,
            TextIndex leftIndex = null, TextIndex rightIndex = null)
        {
            _main = main;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Current.WindowBg;

            _left = new EditorPane(main, this, leftDoc, leftText, leftModified, leftIndex);
            Controls.Add(_left);
            if (rightDoc != null)
            {
                _right = new EditorPane(main, this, rightDoc, rightText ?? "", rightModified, rightIndex);
                Controls.Add(_right);
            }

            _splitTools = new SplitterTools { Visible = false };
            _splitTools.SyncRequested += () =>
            {
                SyncPaneSizes();
                _main.SetTransientMessage("已同步两个窗口大小：左右窗格等宽（50% : 50%）");
            };
            _splitTools.ResetRequested += () =>
            {
                ResetSplitSizes();
                _main.SetTransientMessage("已恢复默认的两个窗口大小：左右各占一半");
            };
            Controls.Add(_splitTools);

            _fuzzBar = new CompareFuzzBar { Visible = false };
            _fuzzBar.ValueChanged += v => _main.ApplyFuzzinessQuick(v);
            Controls.Add(_fuzzBar);

            _active = _left;
            if (_right != null)
            {
                _left.UpdateOverviewVisibility();
                _right.UpdateOverviewVisibility();
            }
            _left.SetCompareStartLine(_leftStartLine);
            if (_right != null) _right.SetCompareStartLine(_rightStartLine);
            UpdateCompareChrome();
            UpdateActiveVisuals();
            if (_right != null) StartSyncWatch();
        }

        private void UpdateCompareChrome()
        {
            bool cmp = IsCompare;
            _splitTools.Visible = cmp;
            _fuzzBar.Visible = cmp;
            if (cmp)
            {
                _fuzzBar.SetValueQuiet(_main.Config.DiffFuzziness);
                _fuzzBar.BringToFront();
                _splitTools.BringToFront();
            }
            PerformLayout();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            // 对比标签页第一次显示时才启动首次对比（后台标签页不浪费计算）
            if (Visible && IsCompare && !_disposed && _diff == null && !_diffPending) ScheduleDiff(true);
        }

        public bool IsCompare { get { return _right != null; } }
        public new EditorPane Left { get { return _left; } }
        public new EditorPane Right { get { return _right; } }
        public EditorPane ActivePane { get { return _active; } }
        public DiffResult Diff { get { return _diff; } }
        public bool DiffPending { get { return _diffPending; } }
        public int CurrentHunk { get { return _currentHunk; } }
        public int PaneCount { get { return IsCompare ? 2 : 1; } }
        public int LeftStartLine { get { return _leftStartLine; } }
        public int RightStartLine { get { return _rightStartLine; } }
        public bool HasCompareStart { get { return _leftStartLine > 0 || _rightStartLine > 0; } }

        public bool IsModified
        {
            get
            {
                if (_left != null && _left.Doc != null && _left.Doc.IsModified) return true;
                if (_right != null && _right.Doc != null && _right.Doc.IsModified) return true;
                return false;
            }
        }

        public bool ContainsPane(EditorPane pane)
        {
            return pane == _left || pane == _right;
        }

        public EditorPane PaneForDocument(TextDocument doc)
        {
            if (_left != null && _left.Doc == doc) return _left;
            if (_right != null && _right.Doc == doc) return _right;
            return null;
        }

        public string BuildTitle()
        {
            if (!IsCompare) return _left.Doc.DisplayName;
            return _left.Doc.DisplayName + " ↔ " + _right.Doc.DisplayName;
        }

        // ------------------------------------------------------------------
        // 对比调度
        // ------------------------------------------------------------------
        public void ScheduleDiff(bool immediate)
        {
            if (_disposed || !IsCompare) return;
            _diffGen++;
            int gen = _diffGen;
            CancelCts();
            _diffCts = new CancellationTokenSource();
            CancellationToken ct = _diffCts.Token;
            string lt = _left.Text;
            string rt = _right.Text;
            bool ignoreWs = _main.Config.IgnoreWhitespace;
            int fuzz = _main.Config.DiffFuzziness;
            int ls = _leftStartLine, rs = _rightStartLine;
            _diffPending = true;
            _main.OnDiffPendingChanged(this);
            RunDiffAsync(lt, rt, ignoreWs, fuzz, ls, rs, immediate ? 0 : DiffDebounceMs, gen, ct);
        }

        private void CancelCts()
        {
            if (_diffCts != null)
            {
                try { _diffCts.Cancel(); } catch { }
                try { _diffCts.Dispose(); } catch { }
                _diffCts = null;
            }
        }

        private async void RunDiffAsync(string lt, string rt, bool ignoreWs, int fuzz, int lStart, int rStart, int delayMs, int gen, CancellationToken ct)
        {
            try
            {
                if (delayMs > 0) await Task.Delay(delayMs, ct).ConfigureAwait(true);
                if (ct.IsCancellationRequested) return;
                Diag.Log("diff start len=" + lt.Length + "/" + rt.Length + " fuzz=" + fuzz);
                DiffResult res = await Task.Run(() => DiffEngine.Compute(lt, rt, ignoreWs, fuzz, lStart, rStart), ct).ConfigureAwait(true);
                Diag.Log("diff computed hunks=" + (res == null ? -1 : res.Hunks.Count));
                if (_disposed || gen != _diffGen || ct.IsCancellationRequested) return;
                ApplyDiffResult(res);
                Diag.Log("diff applied");
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                if (!_disposed && gen == _diffGen)
                {
                    _diffPending = false;
                    _main.OnDiffFailed(this, ex);
                }
            }
        }

        private void ApplyDiffResult(DiffResult res)
        {
            _diff = res;
            _diffPending = false;
            _currentHunk = -1;
            Diag.Log("SetDiff left begin marks=" + (res.LeftMarks == null ? -1 : res.LeftMarks.Length));
            _left.SetDiff(res, true, -1);
            Diag.Log("SetDiff left end");
            if (_right != null) _right.SetDiff(res, false, -1);
            Diag.Log("SetDiff right end");
            // 新差异映射就绪后，以最近交互的窗格为基准把另一侧滚到对应位置（对比期间滚动/改起点后重新对齐）
            if (_syncAnchorPane != null && ContainsPane(_syncAnchorPane) && _right != null)
            {
                SyncScrollFrom(_syncAnchorPane);
            }
            UpdateScrollWatch();
            _main.OnDiffApplied(this);
            Diag.Log("OnDiffApplied end");
        }

        public void SetSingleModeSilent()
        {
            if (_left != null) _left.SetDiff(null, true, -1);
        }

        /// <summary>设置对比起始行（0 基）；起点之前的内容不参与对比。起点行会滚到窗口上方约 1/4 处，并立即重新对比。</summary>
        public void SetCompareStart(int leftLine, int rightLine)
        {
            int lc = _left != null ? Math.Max(1, _left.LineCount) : 1;
            leftLine = Math.Max(0, Math.Min(lc - 1, leftLine));
            if (_right != null)
            {
                int rc = Math.Max(1, _right.LineCount);
                rightLine = Math.Max(0, Math.Min(rc - 1, rightLine));
            }
            else rightLine = 0;
            bool lc2 = leftLine != _leftStartLine;
            bool rc2 = rightLine != _rightStartLine;
            _leftStartLine = leftLine;
            _rightStartLine = rightLine;
            if (_left != null) _left.SetCompareStartLine(leftLine);
            if (_right != null) _right.SetCompareStartLine(rightLine);
            if (IsCompare && !_disposed && (lc2 || rc2))
            {
                // 两侧起点行摆到同一高度：优先上方 1/4 处；任一侧起点上方行数不足时两侧一起减小上留量，保证两窗格逐行对齐
                AlignCompareStarts();
                // 只改动了一侧：新差异算完后以被设置的一侧为基准再校正一次（对齐时通常已无需移动）
                if (lc2 != rc2)
                {
                    _syncAnchorPane = lc2 ? _left : _right;
                }
                else
                {
                    _syncAnchorPane = _active;
                }
                ScheduleDiff(true);
            }
        }

        /// <summary>
        /// 把左右窗格的对比起始行摆到同一水平高度（距顶部 lead 个物理行）：优先上方 1/4 处，
        /// 但两侧上留量都不得超过各自起点上方的行数，因此当某一侧起点靠近文首时，两侧起点行会一起贴近顶部。
        /// </summary>
        private void AlignCompareStarts()
        {
            if (_left == null) return;
            if (_right == null) { _left.AlignLineToQuarter(_leftStartLine); return; }
            int lead = Math.Min(_left.QuarterLeadRows, _right.QuarterLeadRows);
            lead = Math.Min(lead, _left.PhysicalRowOfLogicalLine(_leftStartLine));
            lead = Math.Min(lead, _right.PhysicalRowOfLogicalLine(_rightStartLine));
            if (lead < 0) lead = 0;
            _left.AlignLineToLead(_leftStartLine, lead);
            _right.AlignLineToLead(_rightStartLine, lead);
            UpdateScrollWatch();
        }

        /// <summary>只调整某一个窗格的对比起始行（在光标所在行右键“设为对比起始点”时调用）。</summary>
        public void SetPaneCompareStart(EditorPane pane, int line)
        {
            if (!IsCompare || pane == null || !ContainsPane(pane)) return;
            int clamp = Math.Max(0, Math.Min(Math.Max(0, pane.LineCount - 1), line));
            int ls = _leftStartLine, rs = _rightStartLine;
            if (pane == _left) ls = clamp;
            else rs = clamp;
            bool changed = ls != _leftStartLine || rs != _rightStartLine;
            _syncAnchorPane = pane;
            if (changed)
            {
                SetCompareStart(ls, rs);
                _syncAnchorPane = pane;
                string side = pane == _left ? "左窗格" : "右窗格";
                string msg = clamp > 0
                    ? "已设置对比起始点：" + side + " 第 " + (clamp + 1) + " 行（左第 " + (_leftStartLine + 1) + " 行 / 右第 " + (_rightStartLine + 1) + " 行），正在重新对比…"
                    : "已恢复" + side + "从第 1 行开始对比（左第 " + (_leftStartLine + 1) + " 行 / 右第 " + (_rightStartLine + 1) + " 行），正在重新对比…";
                _main.SetTransientMessage(msg, 4000);
            }
            else
            {
                // 起点未变化也重新对齐一下，保证两侧仍在同一位置
                SyncScrollFrom(pane);
            }
        }

        /// <summary>同步底部模糊度栏的显示数值（不触发重新对比）。</summary>
        public void SetFuzzinessDisplay(int value)
        {
            if (_fuzzBar != null) _fuzzBar.SetValueQuiet(value);
        }

        /// <summary>把另一个文档作为右窗格加入当前单窗格标签，开始对比。</summary>
        public void AttachRight(TextDocument doc, string text, TextIndex index = null)
        {
            if (IsCompare || _disposed) return;
            var pane = new EditorPane(_main, this, doc, text, false, index);
            _right = pane;
            Controls.Add(pane);
            _active = pane;
            _syncAnchorPane = null;
            pane.SetCompareStartLine(_rightStartLine);
            _left.SetCompareStartLine(_leftStartLine);
            UpdateCompareChrome();
            UpdateActiveVisuals();
            _left.UpdateOverviewVisibility();
            pane.UpdateOverviewVisibility();
            StartSyncWatch();
            BeginInvoke((Action)(() => { if (!_disposed && _right == pane) pane.FocusEditor(); }));
            _main.OnViewStructureChanged(this);
            ScheduleDiff(true);
        }

        /// <summary>关闭双窗格中的某一个窗格，剩下的窗格变为单窗格。由 MainForm 调用。</summary>
        public void RemovePane(EditorPane pane)
        {
            if (!IsCompare || !ContainsPane(pane)) return;
            EditorPane remaining = pane == _left ? _right : _left;
            _diffGen++;
            CancelCts();
            _diffPending = false;
            _diff = null;
            _currentHunk = -1;
            _syncingScroll = false;
            _syncAnchorPane = null;
            StopSyncWatch();
            _leftStartLine = 0;
            _rightStartLine = 0;
            Controls.Remove(pane);
            pane.Dispose();
            _left = remaining;
            _right = null;
            _active = remaining;
            _left.SetCompareStartLine(0);
            _left.SetDiff(null, true, -1);
            _left.UpdateOverviewVisibility();
            UpdateCompareChrome();
            UpdateActiveVisuals();
            _main.OnViewStructureChanged(this);
        }

        public void SwapSides()
        {
            if (!IsCompare || _disposed) return;
            _diffGen++;
            CancelCts();
            _diffPending = false;
            _syncingScroll = false;
            _syncAnchorPane = null;
            EditorPane t = _left; _left = _right; _right = t;
            int ts = _leftStartLine; _leftStartLine = _rightStartLine; _rightStartLine = ts;
            _splitRatio = DefaultSplitRatio;
            _diff = null;
            _currentHunk = -1;
            _left.SetCompareStartLine(_leftStartLine);
            _right.SetCompareStartLine(_rightStartLine);
            AlignCompareStarts();
            UpdateScrollWatch();
            UpdateCompareChrome();
            _left.UpdateOverviewVisibility();
            _right.UpdateOverviewVisibility();
            UpdateActiveVisuals();
            _main.OnPanesSwapped(this);
            ScheduleDiff(true);
        }

        // ------------------------------------------------------------------
        // 编辑事件（由 EditorPane 调用）
        // ------------------------------------------------------------------
        internal void OnPaneTextChanged(EditorPane pane)
        {
            if (_disposed) return;
            if (IsCompare)
            {
                // 文本变化后以正在编辑的窗格为对齐基准；旧映射在差异重算完成前作为近似映射继续用于同步滚动
                _syncAnchorPane = pane;
                ScheduleDiff(false);
            }
            _main.OnPaneTextChanged(this, pane);
        }

        /// <summary>
        /// 用户上下滚动/页内跳转后触发：对比模式下始终把另一侧滚到对应位置（左右始终对齐）。
        /// 对齐以“物理行 + 换行内子行”为单位：起点之后按差异映射（自动换行时也能逐行吻合），起点之前按相对起点的偏移同步。
        /// 差异尚未算好（或仍是旧起点）时先按相对起点的偏移同步，差异就绪后再校正。
        /// </summary>
        internal void OnPaneScrolled(EditorPane pane)
        {
            if (_disposed || !IsCompare || _syncingScroll) return;
            if (pane == null || !ContainsPane(pane)) return;
            if (!_main.Config.SyncScroll) { UpdateScrollWatch(); return; }
            _syncAnchorPane = pane;
            SyncScrollFrom(pane);
            if (Diag.Enabled) Diag.Log("scrollsync from " + (pane == _left ? "L" : "R") + " top=" + pane.FirstVisibleLineNumber + " sub=" + pane.TopSubRow);
        }

        /// <summary>重新开启“同步滚动”或需要立即校正时：以当前活动窗格为基准对齐另一侧。</summary>
        public void ResyncScrollNow()
        {
            if (_disposed || !IsCompare || _right == null) return;
            if (!_main.Config.SyncScroll) { UpdateScrollWatch(); return; }
            EditorPane anchor = _active ?? _syncAnchorPane ?? _left;
            if (anchor == null || !ContainsPane(anchor)) anchor = _left;
            _syncAnchorPane = anchor;
            SyncScrollFrom(anchor);
            UpdateScrollWatch();
        }

        private void StartSyncWatch()
        {
            if (_syncWatchTimer == null)
            {
                _syncWatchTimer = new System.Windows.Forms.Timer { Interval = 45 };
                _syncWatchTimer.Tick += (s, e) => OnSyncWatchTick();
                _syncWatchTimer.Start();
            }
            UpdateScrollWatch();
        }

        private void StopSyncWatch()
        {
            if (_syncWatchTimer != null)
            {
                try { _syncWatchTimer.Stop(); _syncWatchTimer.Dispose(); } catch { }
                _syncWatchTimer = null;
            }
            _watchLPhys = _watchRPhys = -1;
        }

        /// <summary>记录两侧当前首可见位置（物理行 + 折行子行）。</summary>
        private void UpdateScrollWatch()
        {
            if (_right == null || _left == null || _left.IsDisposed || _right.IsDisposed)
            {
                _watchLPhys = _watchRPhys = -1;
                return;
            }
            _watchLPhys = _left.FirstVisiblePhysicalRow;
            _watchLSub = _left.TopSubRow;
            _watchRPhys = _right.FirstVisiblePhysicalRow;
            _watchRSub = _right.TopSubRow;
        }

        /// <summary>
        /// 轮询兜底：无论首可见行变化来自滚轮、滚动条拖动、键盘、鼠标选择、焦点切换还是控件自身的自动滚动，
        /// 只要发现某一侧变化而另一侧未动，就立即把另一侧对齐过去，保证“上下滚动左右始终对齐”。
        /// </summary>
        private void OnSyncWatchTick()
        {
            if (_disposed || !IsCompare || _right == null || _left == null || _watchBusy) return;
            if (!_main.Config.SyncScroll || _syncingScroll) { UpdateScrollWatch(); return; }
            if (_left.IsDisposed || _right.IsDisposed) return;
            if (_left.IsBusy || _right.IsBusy) { UpdateScrollWatch(); return; }
            if (_watchLPhys < 0 || _watchRPhys < 0) { UpdateScrollWatch(); return; }
            int lp = _left.FirstVisiblePhysicalRow, ls = _left.TopSubRow;
            int rp = _right.FirstVisiblePhysicalRow, rs = _right.TopSubRow;
            bool lchg = lp != _watchLPhys || ls != _watchLSub;
            bool rchg = rp != _watchRPhys || rs != _watchRSub;
            if (!lchg && !rchg) return;
            _watchBusy = true;
            try
            {
                EditorPane anchor = lchg && !rchg ? _left : (rchg && !lchg ? _right : (_syncAnchorPane ?? _active));
                if (anchor == null || !ContainsPane(anchor)) anchor = _left;
                _syncAnchorPane = anchor;
                if (Diag.Enabled) Diag.Log("watch L=" + lp + " R=" + rp + " lchg=" + lchg + " rchg=" + rchg + " anchor=" + (anchor == _left ? "L" : "R"));
                SyncScrollFrom(anchor);
            }
            catch { }
            finally
            {
                _watchBusy = false;
                UpdateScrollWatch();
            }
        }

        /// <summary>以 source 窗格首可见位置为基准，滚动另一窗格到映射后的对应位置。</summary>
        private void SyncScrollFrom(EditorPane source)
        {
            if (_disposed || !IsCompare || source == null) return;
            if (!_main.Config.SyncScroll) { UpdateScrollWatch(); return; }
            EditorPane other = source == _left ? _right : _left;
            if (other == null || other.IsDisposed) return;
            int srcCount = source.LineCount, dstCount = other.LineCount;
            if (srcCount <= 0 || dstCount <= 0) return;
            int topLine = source.FirstVisibleLineNumber;
            int subRow = source.TopSubRow;
            bool fromLeft = source == _left;
            int srcStart = fromLeft ? _leftStartLine : _rightStartLine;
            int dstStart = fromLeft ? _rightStartLine : _leftStartLine;
            DiffResult d = _diff;
            bool useDiff = d != null && d.LeftLineCount == _left.LineCount && d.RightLineCount == (_right != null ? _right.LineCount : 0)
                && d.StartLeftLine == _leftStartLine && d.StartRightLine == _rightStartLine;
            int targetLine;
            if (useDiff && topLine >= srcStart)
                targetLine = fromLeft ? d.MapLeftToRight(topLine, true) : d.MapRightToLeft(topLine, true);
            else
                // 起点之前（不参与对比的前缀）或差异尚未就绪：保持与起点相同的相对偏移，两侧画面始终逐行对齐
                targetLine = dstStart + (topLine - srcStart);
            if (targetLine < 0) targetLine = 0;
            if (targetLine > dstCount - 1) targetLine = dstCount - 1;
            int targetPhys = other.PhysicalRowOfLogicalLine(targetLine);
            int rows = other.PhysicalRowsOfLogicalLine(targetLine);
            int sub = Math.Max(0, Math.Min(subRow, rows - 1));
            _syncingScroll = true;
            try { other.ScrollFirstVisiblePhysicalRow(targetPhys + sub); }
            finally { _syncingScroll = false; UpdateScrollWatch(); }
            if (Diag.Enabled) Diag.Log("sync " + (fromLeft ? "L->R" : "R->L") + " top=" + topLine + " target=" + targetLine + " tPhys=" + (targetPhys + sub) + " otherTop=" + other.FirstVisibleLineNumber);
        }

        internal bool IsSyncingScroll { get { return _syncingScroll; } }

        // ------------------------------------------------------------------
        // 差异导航
        // ------------------------------------------------------------------
        public void NavigateDiff(int delta)
        {
            if (!IsCompare) return;
            if (_diffPending)
            {
                _main.SetTransientMessage("正在对比，请稍候…");
                return;
            }
            if (_diff == null || _diff.Hunks.Count == 0)
            {
                _main.SetTransientMessage("两份文件内容一致，没有差异");
                return;
            }
            int count = _diff.Hunks.Count;
            int cur = _currentHunk;
            if (cur < 0) cur = delta >= 0 ? -1 : count;
            int next = ((cur + delta) % count + count) % count;
            JumpToHunk(next);
        }

        public void JumpToHunk(int index)
        {
            if (_disposed || !IsCompare || _diff == null) return;
            if (index < 0 || index >= _diff.Hunks.Count) return;
            _currentHunk = index;
            DiffHunk h = _diff.Hunks[index];
            _left.SetCurrentHunk(index);
            if (_right != null) _right.SetCurrentHunk(index);
            int lLine = h.LeftCount > 0 ? h.LeftStart : Math.Min(h.LeftStart, _left.LineCount - 1);
            int rLine = h.RightCount > 0 ? h.RightStart : Math.Min(h.RightStart, _right.LineCount - 1);
            _syncAnchorPane = null;
            _syncingScroll = true;
            try
            {
                _left.ScrollToLine(lLine, true, true);
                _right.ScrollToLine(rLine, true, true);
            }
            finally { _syncingScroll = false; UpdateScrollWatch(); }
            _main.OnHunkNavigated(this, index);
        }

        // ------------------------------------------------------------------
        // 活动窗格与布局
        // ------------------------------------------------------------------
        public void SetActivePane(EditorPane pane)
        {
            if (pane == null || !ContainsPane(pane)) return;
            if (_active == pane)
            {
                UpdateActiveVisuals();
                return;
            }
            _active = pane;
            UpdateActiveVisuals();
            _main.OnActivePaneChanged();
        }

        private void UpdateActiveVisuals()
        {
            if (_left != null) _left.SetActive(_active == _left);
            if (_right != null) _right.SetActive(_active == _right);
        }

        public void SwitchActivePane()
        {
            if (!IsCompare) return;
            SetActivePane(_active == _left ? _right : _left);
            _active.FocusEditor();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Current.WindowBg;
            if (_left != null) _left.ApplyTheme();
            if (_right != null) _right.ApplyTheme();
            if (_fuzzBar != null) _fuzzBar.ApplyTheme();
            if (_splitTools != null) _splitTools.ApplyTheme();
            Invalidate();
        }

        public void ApplyTextOptions()
        {
            if (_left != null) _left.ApplyTextOptions();
            if (_right != null) _right.ApplyTextOptions();
            RefreshFormattingAll();
        }

        public void RefreshFormattingAll()
        {
            if (_left != null) _left.RefreshFormatting();
            if (_right != null) _right.RefreshFormatting();
        }

        public void ApplyFont()
        {
            if (_left != null) _left.ApplyFont();
            if (_right != null) _right.ApplyFont();
        }

        private int SplitterWidth { get { return Ui.Px(SplitterLogicalWidth); } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (_left == null) return;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (!IsCompare)
            {
                _left.SetBounds(0, 0, w, h);
                return;
            }
            // 构造过程中 Controls.Add 会提前触发 OnLayout，此时底部栏按钮尚未创建
            if (_right == null || _splitTools == null || _fuzzBar == null) return;
            int sw = SplitterWidth;
            int barH = _fuzzBar.Height;
            int paneH = Math.Max(0, h - barH);
            int usable = Math.Max(0, w - sw);
            int min = Math.Min(Ui.Px(180), usable / 2);
            int lw = (int)Math.Round(usable * _splitRatio);
            if (lw < min) lw = min;
            if (lw > usable - min) lw = usable - min;
            _left.SetBounds(0, 0, lw, paneH);
            _right.SetBounds(lw + sw, 0, Math.Max(0, usable - lw), paneH);
            _fuzzBar.SetBounds(0, paneH, w, barH);
            // 分隔条最下方的两个快捷按钮：水平居中于分隔条
            int tw = _splitTools.Width, th = _splitTools.Height;
            int tx = lw + sw / 2 - tw / 2;
            int ty = Math.Max(0, paneH - th - Ui.Px(5));
            _splitTools.SetBounds(tx, ty, tw, th);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!IsCompare || _left == null || _right == null) return;
            var p = Theme.Current;
            int sw = SplitterWidth;
            int x = _left.Right;
            int paneH = _left.Height;
            using (var b = new SolidBrush(p.WindowBg)) e.Graphics.FillRectangle(b, x, 0, sw, paneH);
            Color c = (_draggingSplit || _hoverSplit) ? p.Accent : p.Border;
            using (var b = new SolidBrush(c)) e.Graphics.FillRectangle(b, x + sw / 2 - Math.Max(1, Ui.Px(1)) / 2, 0, Math.Max(1, Ui.Px(1)), paneH);
            // 中部抓手小点
            Color grip = (_draggingSplit || _hoverSplit) ? p.Accent : p.BorderStrong;
            using (var b = new SolidBrush(grip))
            {
                int cx = x + sw / 2;
                int cy = paneH / 2;
                int dot = Math.Max(2, Ui.Px(2));
                for (int i = -2; i <= 2; i++)
                    e.Graphics.FillEllipse(b, cx - dot / 2f, cy + i * Ui.Px(7) - dot / 2f, dot, dot);
            }
        }

        private bool InSplitter(Point pt)
        {
            if (!IsCompare || _left == null || _right == null) return false;
            return pt.Y >= 0 && pt.Y < _left.Height && pt.X >= _left.Right && pt.X < _right.Left;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingSplit)
            {
                int sw = SplitterWidth;
                int usable = Math.Max(1, ClientSize.Width - sw);
                float ratio = (e.X - sw / 2f) / usable;
                float lo = 0.15f, hi = 0.85f;
                if (usable < Ui.Px(520)) { lo = 0.3f; hi = 0.7f; }
                if (ratio < lo) ratio = lo;
                if (ratio > hi) ratio = hi;
                _splitRatio = ratio;
                PerformLayout();
                Invalidate();
                return;
            }
            bool hov = InSplitter(e.Location);
            if (hov != _hoverSplit)
            {
                _hoverSplit = hov;
                Cursor = hov ? Cursors.VSplit : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_draggingSplit && _hoverSplit)
            {
                _hoverSplit = false; Cursor = Cursors.Default; Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && InSplitter(e.Location))
            {
                _draggingSplit = true;
                Capture = true;
                Cursor = Cursors.VSplit;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingSplit)
            {
                _draggingSplit = false;
                Capture = false;
                _hoverSplit = InSplitter(e.Location);
                Cursor = _hoverSplit ? Cursors.VSplit : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && InSplitter(e.Location))
            {
                _splitRatio = DefaultSplitRatio;
                PerformLayout();
                Invalidate();
            }
        }

        /// <summary>一键同步两个窗口大小：把左右两个窗格设为等宽（分隔条回到正中）。</summary>
        public void SyncPaneSizes()
        {
            _splitRatio = DefaultSplitRatio;
            if (IsCompare) { PerformLayout(); Invalidate(); }
        }

        /// <summary>恢复默认的两个窗口大小：分栏比例恢复为默认值（左右各占一半）。</summary>
        public void ResetSplitSizes()
        {
            _splitRatio = DefaultSplitRatio;
            if (IsCompare) { PerformLayout(); Invalidate(); }
        }

        public void ResetSplitRatio()
        {
            ResetSplitSizes();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                _diffGen++;
                CancelCts();
                StopSyncWatch();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>分隔条最下方的两个小按钮：一键同步左右两个窗口大小、恢复默认两个窗口大小。</summary>
    public sealed class SplitterTools : Control
    {
        private readonly ToolTip _tip = new ToolTip();
        private int _hover = -1; // 0 同步大小，1 恢复默认
        private int _down = -1;
        private Rectangle _rSync, _rReset;

        public event Action SyncRequested;
        public event Action ResetRequested;

        public SplitterTools()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = Ui.Px(28);
            Height = Ui.Px(52);
            TabStop = false;
            _tip.InitialDelay = 350;
        }

        public void ApplyTheme() { Invalidate(); }

        private void LayoutButtons()
        {
            int pad = Ui.Px(3), gap = Ui.Px(2);
            int bw = Math.Max(8, Width - pad * 2);
            int bh = Math.Max(8, (Height - pad * 2 - gap) / 2);
            _rSync = new Rectangle(pad, pad, bw, bh);
            _rReset = new Rectangle(pad, pad + bh + gap, bw, bh);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.WindowBg);
            var body = new Rectangle(0, 0, Width - 1, Height - 1);
            Gfx.FillRound(g, body, Ui.Px(6), p.PanelBg);
            Gfx.DrawRound(g, body, Ui.Px(6), p.BorderStrong);
            LayoutButtons();
            DrawButton(g, p, _rSync, _hover == 0, true);
            DrawButton(g, p, _rReset, _hover == 1, false);
        }

        private void DrawButton(Graphics g, ThemePalette p, Rectangle r, bool hot, bool syncIcon)
        {
            if (hot) Gfx.FillRound(g, r, Ui.Px(4), p.Accent);
            Color c = hot ? p.AccentText : p.TextSecondary;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (syncIcon)
            {
                // 两个等宽的竖条：左右窗口一样大
                int bw = Ui.Px(6), bh = Ui.Px(15), gap = Ui.Px(3);
                int total = bw * 2 + gap;
                int x = r.X + (r.Width - total) / 2, y = r.Y + (r.Height - bh) / 2;
                Gfx.FillRound(g, new Rectangle(x, y, bw, bh), Ui.Px(2), c);
                Gfx.FillRound(g, new Rectangle(x + bw + gap, y, bw, bh), Ui.Px(2), c);
            }
            else
            {
                // 环形箭头：恢复默认大小
                float s = Ui.Px(15);
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                float rad = s / 2f - Ui.Pxf(0.8f);
                float start = -55f, sweep = 285f;
                using (var pen = new Pen(c, Math.Max(1.5f, Ui.Pxf(1.7f))))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, cx - rad, cy - rad, rad * 2, rad * 2, start, sweep);
                }
                // 箭头（位于圆弧起点处）
                double a0 = start * Math.PI / 180.0;
                float px = cx + (float)(rad * Math.Cos(a0));
                float py = cy + (float)(rad * Math.Sin(a0));
                float tx = (float)(-Math.Sin(a0)), ty = (float)(Math.Cos(a0));
                float tip = Ui.Px(4.2f), half = Ui.Px(3.2f);
                // 让箭头朝向逆时针方向（箭头头部指向圆弧起点）
                var pts = new[]
                {
                    new PointF(px - tx * tip, py - ty * tip),
                    new PointF(px + ty * half, py - tx * half),
                    new PointF(px - ty * half, py + tx * half)
                };
                using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
            }
            g.SmoothingMode = SmoothingMode.Default;
        }

        private int Hit(Point pt)
        {
            LayoutButtons();
            if (_rSync.Contains(pt)) return 0;
            if (_rReset.Contains(pt)) return 1;
            return -1;
        }

        private void UpdateHover(int h)
        {
            if (_hover == h) return;
            _hover = h;
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            _tip.SetToolTip(this, h == 0 ? "一键同步两个窗口大小（左右等宽）" : (h == 1 ? "恢复默认两个窗口大小（左右各占一半）" : ""));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateHover(Hit(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _down = -1;
            UpdateHover(-1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _down = Hit(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int h = Hit(e.Location);
            int was = _down;
            _down = -1;
            if (h >= 0 && h == was)
            {
                var ev = h == 0 ? SyncRequested : ResetRequested;
                if (ev != null) ev();
            }
            UpdateHover(Hit(e.Location));
        }
    }

    /// <summary>双窗对比时显示在两窗格下方的模糊度快速调节栏：拖动即生效并重新对比。</summary>
    public sealed class CompareFuzzBar : Control
    {
        private readonly TrackBar _bar;
        private readonly ToolTip _tip = new ToolTip();
        private bool _quiet;
        private int _lastNotified = -1;

        public event Action<int> ValueChanged;

        public CompareFuzzBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Ui.Px(36);
            TabStop = false;
            BackColor = Theme.Current.PanelBg;
            _bar = new TrackBar
            {
                Minimum = 0, Maximum = 100, TickFrequency = 10, SmallChange = 1, LargeChange = 5,
                AutoSize = false, TickStyle = TickStyle.None, BackColor = Theme.Current.PanelBg,
                Value = 50, TabStop = true
            };
            _bar.ValueChanged += (s, e) => OnBarChanged();
            _bar.Scroll += (s, e) => OnBarChanged();
            Controls.Add(_bar);
            _tip.SetToolTip(_bar, "对比模糊度：0 最严格 · 100 最宽松（拖动后立即重新对比）");
            _tip.InitialDelay = 450;
        }

        public int Value { get { return _bar.Value; } }

        private void OnBarChanged()
        {
            if (_quiet) return;
            int v = _bar.Value;
            Invalidate();
            if (v == _lastNotified) return;
            _lastNotified = v;
            var h = ValueChanged;
            if (h != null) h(v);
        }

        /// <summary>由外部（设置对话框、恢复配置等）更新显示值，不触发 ValueChanged。</summary>
        public void SetValueQuiet(int v)
        {
            v = Math.Max(0, Math.Min(100, v));
            _quiet = true;
            try
            {
                if (_bar.Value != v) _bar.Value = v;
                _lastNotified = v;
            }
            finally { _quiet = false; }
            Invalidate();
        }

        public void ApplyTheme()
        {
            var p = Theme.Current;
            BackColor = p.PanelBg;
            _bar.BackColor = p.PanelBg;
            Invalidate();
        }

        private int LabelX { get { return Ui.Px(12); } }
        private int LabelW { get { return Ui.Px(46); } }
        private int BarX { get { return LabelX + LabelW + Ui.Px(2); } }
        private int BarW { get { return Math.Min(Ui.Px(230), Math.Max(Ui.Px(100), Width / 4)); } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (_bar == null) return; // 构造函数设置 Height 时就会触发一次
            int bh = Ui.Px(26);
            _bar.SetBounds(BarX, Math.Max(0, (Height - bh) / 2), BarW, bh);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            var g = e.Graphics;
            g.Clear(p.PanelBg);
            using (var pen = new Pen(p.Border)) g.DrawLine(pen, 0, 0, Width, 0);
            int H = Height;
            var fLabel = UiFonts.Get(9f, FontStyle.Bold);
            TextRenderer.DrawText(g, "模糊度", fLabel, new Rectangle(LabelX, 0, LabelW, H), p.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            int v = _bar.Value;
            var fVal = UiFonts.Get(12f, FontStyle.Bold);
            int vw = TextRenderer.MeasureText(g, "100", fVal, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            int vx = BarX + _bar.Width + Ui.Px(8);
            TextRenderer.DrawText(g, v.ToString(), fVal, new Rectangle(vx, 0, vw + Ui.Px(2), H), p.Accent,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            int dx = vx + vw + Ui.Px(12);
            int hintW = 0;
            int dw = Width - dx - Ui.Px(12);
            var fHint = UiFonts.Get(8.5f);
            const string hint = "0 严格 · 100 宽松";
            if (dw > Ui.Px(260))
            {
                hintW = TextRenderer.MeasureText(g, hint, fHint, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                TextRenderer.DrawText(g, hint, fHint, new Rectangle(Width - Ui.Px(14) - hintW, 0, hintW, H), p.TextMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                dw -= hintW + Ui.Px(16);
            }
            if (dw > 60)
            {
                var fDesc = UiFonts.Get(9f);
                string desc = Gfx.Ellipsize(g, CompareSettingsDialog.DescribeFuzziness(v), fDesc, dw);
                TextRenderer.DrawText(g, desc, fDesc, new Rectangle(dx, 0, dw, H), p.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
