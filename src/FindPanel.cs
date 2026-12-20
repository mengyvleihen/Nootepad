using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>底部内嵌的查找/替换栏（非模态）。</summary>
    public sealed class FindPanel : Panel
    {
        private readonly TextBox _findBox;
        private readonly TextBox _replaceBox;
        private readonly Label _lblFind;
        private readonly Label _lblReplace;
        private readonly Label _resultLabel;
        private readonly FlatButton _btnPrev;
        private readonly FlatButton _btnNext;
        private readonly FlatButton _btnCase;
        private readonly FlatButton _btnClose;
        private readonly FlatButton _btnReplace;
        private readonly FlatButton _btnReplaceAll;
        private bool _replaceMode;
        private bool _resultError;

        public event Action<string> QueryChanged;
        public event Action<bool> NavigateRequested;
        public event Action ReplaceRequested;
        public event Action ReplaceAllRequested;
        public event Action CaseChanged;
        public event Action CloseRequested;

        public FindPanel()
        {
            DoubleBuffered = true;
            Visible = false;
            TabStop = false;

            _findBox = new TextBox { BorderStyle = BorderStyle.FixedSingle, Font = UiFonts.Get(10f), TabIndex = 0 };
            _replaceBox = new TextBox { BorderStyle = BorderStyle.FixedSingle, Font = UiFonts.Get(10f), TabIndex = 1 };
            _lblFind = new Label { Text = "查找", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = UiFonts.Get(9f) };
            _lblReplace = new Label { Text = "替换", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = UiFonts.Get(9f) };
            _resultLabel = new Label { Text = "", AutoSize = false, TextAlign = ContentAlignment.MiddleRight, Font = UiFonts.Get(8.5f) };

            _btnPrev = new FlatButton { Text = "上一个" };
            _btnNext = new FlatButton { Text = "下一个", Style = FlatButton.ButtonStyle.Primary };
            _btnCase = new FlatButton { Text = "Aa 区分大小写", IsToggle = true };
            _btnClose = new FlatButton { Text = "✕", Style = FlatButton.ButtonStyle.Ghost };
            _btnReplace = new FlatButton { Text = "替换" };
            _btnReplaceAll = new FlatButton { Text = "全部替换" };

            Controls.Add(_findBox); Controls.Add(_replaceBox);
            Controls.Add(_lblFind); Controls.Add(_lblReplace); Controls.Add(_resultLabel);
            Controls.Add(_btnPrev); Controls.Add(_btnNext); Controls.Add(_btnCase); Controls.Add(_btnClose);
            Controls.Add(_btnReplace); Controls.Add(_btnReplaceAll);

            _findBox.TextChanged += (s, e) => { var h = QueryChanged; if (h != null) h(_findBox.Text); };
            _findBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    var h = NavigateRequested; if (h != null) h((Control.ModifierKeys & Keys.Shift) == 0);
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    var h = CloseRequested; if (h != null) h();
                }
            };
            _replaceBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if ((Control.ModifierKeys & Keys.Shift) != 0) { var h = NavigateRequested; if (h != null) h(false); }
                    else { var h = ReplaceRequested; if (h != null) h(); }
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    var h = CloseRequested; if (h != null) h();
                }
            };
            _btnPrev.Clicked += () => { var h = NavigateRequested; if (h != null) h(false); };
            _btnNext.Clicked += () => { var h = NavigateRequested; if (h != null) h(true); };
            _btnClose.Clicked += () => { var h = CloseRequested; if (h != null) h(); };
            _btnReplace.Clicked += () => { var h = ReplaceRequested; if (h != null) h(); };
            _btnReplaceAll.Clicked += () => { var h = ReplaceAllRequested; if (h != null) h(); };
            _btnCase.Clicked += () =>
            {
                _btnCase.Toggled = !_btnCase.Toggled;
                var h = CaseChanged; if (h != null) h();
            };
            Height = Ui.Px(36);
        }

        public string Query { get { return _findBox.Text; } }
        public string Replacement { get { return _replaceBox.Text; } }
        public bool CaseSensitive { get { return _btnCase.Toggled; } }
        public bool ReplaceMode { get { return _replaceMode; } }
        public TextBox FindTextBox { get { return _findBox; } }
        public TextBox ReplaceTextBox { get { return _replaceBox; } }
        public TextBox ActiveInput
        {
            get
            {
                if (!Visible) return null;
                if (_findBox.Focused) return _findBox;
                if (_replaceBox.Focused) return _replaceBox;
                return null;
            }
        }

        public void Open(bool replaceMode, string initialQuery, bool caseSensitive)
        {
            _replaceMode = replaceMode;
            if (initialQuery != null && _findBox.Text != initialQuery)
            {
                _findBox.Text = initialQuery;
            }
            _btnCase.Toggled = caseSensitive;
            Visible = true;
            Height = Ui.Px(_replaceMode ? 70 : 36);
            _replaceBox.Visible = _replaceMode;
            _lblReplace.Visible = _replaceMode;
            _btnReplace.Visible = _replaceMode;
            _btnReplaceAll.Visible = _replaceMode;
            PerformLayout();
            Invalidate();
        }

        public void SetResult(string text, bool isError)
        {
            _resultError = isError;
            _resultLabel.Text = text ?? "";
            _resultLabel.ForeColor = isError ? Theme.Current.FindNoMatch : Theme.Current.TextSecondary;
        }

        public void FocusFind()
        {
            if (!_findBox.Focused) _findBox.Focus();
            _findBox.SelectAll();
        }

        public void FocusReplaceIfAvailable(bool selectAll)
        {
            if (_replaceMode)
            {
                _replaceBox.Focus();
                if (selectAll) _replaceBox.SelectAll();
            }
            else _findBox.Focus();
        }

        public void ApplyTheme()
        {
            var p = Theme.Current;
            BackColor = p.PanelBg;
            _findBox.BackColor = p.InputBg; _findBox.ForeColor = p.InputTextColor();
            _replaceBox.BackColor = p.InputBg; _replaceBox.ForeColor = p.InputTextColor();
            _lblFind.BackColor = p.PanelBg; _lblFind.ForeColor = p.TextSecondary;
            _lblReplace.BackColor = p.PanelBg; _lblReplace.ForeColor = p.TextSecondary;
            _resultLabel.BackColor = p.PanelBg; _resultLabel.ForeColor = _resultError ? p.FindNoMatch : p.TextSecondary;
            _btnPrev.ApplyTheme(); _btnNext.ApplyTheme(); _btnCase.ApplyTheme(); _btnClose.ApplyTheme();
            _btnReplace.ApplyTheme(); _btnReplaceAll.ApplyTheme();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.Current;
            e.Graphics.Clear(p.PanelBg);
            using (var pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int W = ClientSize.Width;
            int rowH = Ui.Px(34);
            int top = 1;
            int btnH = Ui.Px(26);
            int closeW = Ui.Px(28), caseW = Ui.Px(98), navW = Ui.Px(58), resultW = Ui.Px(72);
            int gap = Ui.Px(6);
            int xR = W - Ui.Px(10);

            // 第一行（从右往左）
            var rClose = new Rectangle(xR - closeW, top + (rowH - btnH) / 2, closeW, btnH); xR = rClose.Left - gap;
            var rCase = new Rectangle(xR - caseW, top + (rowH - btnH) / 2, caseW, btnH); xR = rCase.Left - gap;
            var rNext = new Rectangle(xR - navW, top + (rowH - btnH) / 2, navW, btnH); xR = rNext.Left - gap;
            var rPrev = new Rectangle(xR - navW, top + (rowH - btnH) / 2, navW, btnH); xR = rPrev.Left - gap;
            var rResult = new Rectangle(xR - resultW, top, resultW, rowH); xR = rResult.Left - Ui.Px(4);

            int leftLabel = Ui.Px(12), labelW = Ui.Px(38);
            int boxX = leftLabel + labelW + Ui.Px(2);
            int boxW = Math.Max(Ui.Px(80), xR - boxX - Ui.Px(6));
            int tbH = _findBox.PreferredHeight;
            _lblFind.SetBounds(leftLabel, top, labelW, rowH);
            _findBox.SetBounds(boxX, top + (rowH - tbH) / 2, boxW, tbH);
            _resultLabel.SetBounds(rResult.X, top + (rowH - btnH) / 2, rResult.Width, btnH);
            _btnPrev.Bounds = rPrev; _btnNext.Bounds = rNext; _btnCase.Bounds = rCase; _btnClose.Bounds = rClose;

            if (_replaceMode)
            {
                int top2 = top + rowH;
                int raW = Ui.Px(80), repW = Ui.Px(58);
                var rRepAll = new Rectangle(W - Ui.Px(10) - raW, top2 + (rowH - btnH) / 2, raW, btnH);
                var rRep = new Rectangle(rRepAll.Left - gap - repW, top2 + (rowH - btnH) / 2, repW, btnH);
                int rtbH = _replaceBox.PreferredHeight;
                _lblReplace.SetBounds(leftLabel, top2, labelW, rowH);
                int rboxW = Math.Max(Ui.Px(80), rRep.Left - gap - boxX);
                _replaceBox.SetBounds(boxX, top2 + (rowH - rtbH) / 2, rboxW, rtbH);
                _btnReplace.Bounds = rRep; _btnReplaceAll.Bounds = rRepAll;
            }
        }
    }

    internal static class ThemeColorExtensions
    {
        public static Color InputTextColor(this ThemePalette p) { return p.TextPrimary; }
    }
}
