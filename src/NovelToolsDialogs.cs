using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>小说校对工具设置：行首缩进字符、是否跳过章节行、章节标题识别正则、数字转汉字风格。</summary>
    public sealed class NovelToolsDialog : Form
    {
        private readonly TextBox _indentBox;
        private readonly FlatButton _btnSkipChapter;
        private readonly TextBox _patternBox;
        private readonly FlatButton _btnStyleStd;
        private readonly FlatButton _btnStyleDigits;
        private readonly Label _preview;
        private readonly FlatButton _btnReset;
        private readonly FlatButton _btnCancel;
        private readonly FlatButton _btnOk;
        private bool _skipChapter;
        private bool _digitStyle;

        public string IndentText { get; private set; }
        public bool SkipChapterLines { get { return _skipChapter; } }
        public string ChapterPattern { get; private set; }
        public bool DigitStyle { get { return _digitStyle; } }

        public NovelToolsDialog(string indentText, bool skipChapter, string chapterPattern, bool digitStyle)
        {
            var p = Theme.Current;
            IndentText = string.IsNullOrEmpty(indentText) ? NovelTools.DefaultIndent : indentText;
            ChapterPattern = string.IsNullOrWhiteSpace(chapterPattern) ? NovelTools.DefaultChapterPattern : chapterPattern;
            _skipChapter = skipChapter;
            _digitStyle = digitStyle;

            Text = "小说校对工具设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = p.PanelBg; ForeColor = p.TextPrimary;
            Font = UiFonts.Get(9.5f);
            ClientSize = new Size(Ui.Px(620), Ui.Px(456));
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            int W = ClientSize.Width, H = ClientSize.Height;
            int margin = Ui.Px(24), contentW = W - margin * 2;

            // ---------------- 行首缩进 ----------------
            var h1 = DialogUi.Section("行首缩进", margin, Ui.Px(16), contentW);
            Controls.Add(h1);

            var lIndent = DialogUi.Text("缩进字符", 9f, p.TextPrimary, Ui.Px(24), Ui.Px(46), Ui.Px(72), Ui.Px(28));
            Controls.Add(lIndent);
            _indentBox = DialogUi.Box(IndentText, Ui.Px(100), Ui.Px(43), Ui.Px(150), Ui.Px(28));
            Controls.Add(_indentBox);
            var lIndentHint = DialogUi.Text("默认两个全角空格（　　）；也可填空格、Tab 或自定义符号", 8.5f, p.TextSecondary,
                Ui.Px(264), Ui.Px(46), Ui.Px(332), Ui.Px(28));
            Controls.Add(lIndentHint);

            _btnSkipChapter = new FlatButton
            {
                Text = "跳过章节标题行（不为章节行加缩进）",
                IsToggle = true, Toggled = _skipChapter,
                Font = UiFonts.Get(9f)
            };
            _btnSkipChapter.SetBounds(Ui.Px(100), Ui.Px(82), Ui.Px(280), Ui.Px(28));
            _btnSkipChapter.Clicked += () =>
            {
                _skipChapter = !_skipChapter;
                _btnSkipChapter.Toggled = _skipChapter;
            };
            Controls.Add(_btnSkipChapter);

            Controls.Add(DialogUi.Separator(margin, Ui.Px(124), contentW, p.Border));

            // ---------------- 章节序号 ----------------
            Controls.Add(DialogUi.Section("章节序号", margin, Ui.Px(134), contentW));
            Controls.Add(DialogUi.Text("章节标题识别规则（正则表达式，第 1 个括号内为数字部分）：", 9f, p.TextPrimary,
                margin, Ui.Px(160), contentW, Ui.Px(22)));
            _patternBox = DialogUi.Box(ChapterPattern, margin, Ui.Px(186), contentW, Ui.Px(28));
            _patternBox.Font = UiFonts.Get(9.5f);
            Controls.Add(_patternBox);
            Controls.Add(DialogUi.Text(
                "逐行匹配，每行只转换第一处；未写括号时转换整个匹配。默认匹配“第X章 / 回 / 卷 / 节 …”。\n示例：^Chapter\\s+([0-9]+)　　^【第([零一二三四五六七八九十百0-9]+)回】",
                8.5f, p.TextSecondary, margin, Ui.Px(220), contentW, Ui.Px(42)));

            Controls.Add(DialogUi.Text("阿拉伯数字 → 汉字时的风格：", 9f, p.TextPrimary,
                margin, Ui.Px(270), Ui.Px(200), Ui.Px(28)));
            _btnStyleStd = new FlatButton { Text = "规范读法（十二、一百零五）", IsToggle = true, Toggled = !_digitStyle };
            _btnStyleStd.SetBounds(Ui.Px(228), Ui.Px(268), Ui.Px(186), Ui.Px(30));
            _btnStyleDigits = new FlatButton { Text = "逐位读法（一二、一〇五）", IsToggle = true, Toggled = _digitStyle };
            _btnStyleDigits.SetBounds(Ui.Px(422), Ui.Px(268), Ui.Px(172), Ui.Px(30));
            _btnStyleStd.Clicked += () => SetDigitStyle(false);
            _btnStyleDigits.Clicked += () => SetDigitStyle(true);
            Controls.Add(_btnStyleStd);
            Controls.Add(_btnStyleDigits);

            Controls.Add(DialogUi.Separator(margin, Ui.Px(316), contentW, p.Border));

            // ---------------- 预览 ----------------
            Controls.Add(DialogUi.Section("效果预览", margin, Ui.Px(326), contentW));
            _preview = DialogUi.Text("", 9f, p.TextPrimary, margin, Ui.Px(352), contentW, Ui.Px(46));
            Controls.Add(_preview);

            // ---------------- 按钮 ----------------
            int by = H - Ui.Px(46), bh = Ui.Px(30);
            _btnReset = new FlatButton { Text = "恢复默认", Font = UiFonts.Get(9.5f) };
            _btnReset.SetBounds(margin, by, Ui.Px(96), bh);
            _btnCancel = new FlatButton { Text = "取消", Font = UiFonts.Get(9.5f) };
            _btnCancel.SetBounds(W - margin - Ui.Px(92) - Ui.Px(8) - Ui.Px(84), by, Ui.Px(84), bh);
            _btnOk = new FlatButton { Text = "确定", Style = FlatButton.ButtonStyle.Primary, Font = UiFonts.Get(9.5f) };
            _btnOk.SetBounds(W - margin - Ui.Px(92), by, Ui.Px(92), bh);
            _btnReset.Clicked += () =>
            {
                _indentBox.Text = NovelTools.DefaultIndent;
                _patternBox.Text = NovelTools.DefaultChapterPattern;
                _skipChapter = true; _btnSkipChapter.Toggled = true;
                SetDigitStyle(false);
            };
            _btnCancel.Clicked += () => { DialogResult = DialogResult.Cancel; Close(); };
            _btnOk.Clicked += TryAccept;
            Controls.Add(_btnReset); Controls.Add(_btnCancel); Controls.Add(_btnOk);

            _indentBox.TextChanged += (s, e) => ClearErrorIndent();
            _patternBox.TextChanged += (s, e) => UpdatePreview();

            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; DialogResult = DialogResult.Cancel; Close(); }
                else if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; TryAccept(); }
            };
            Shown += (s, e) =>
            {
                _indentBox.Focus();
                _indentBox.SelectAll();
                // 章节规则较长时让输入框从头显示，而不是停在末尾
                try { _patternBox.Select(0, 0); _patternBox.ScrollToCaret(); } catch { }
            };
            Paint += (s, e) => { using (var pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, 0, Width, 0); };
            UpdatePreview();
        }

        private void ClearErrorIndent()
        {
            if (_indentBox.Text.Length > 0 && _preview.ForeColor.ToArgb() == Theme.Current.FindNoMatch.ToArgb() && _preview.Tag as string == "indent")
            {
                _preview.Tag = null;
                UpdatePreview();
            }
        }

        private void SetDigitStyle(bool digits)
        {
            _digitStyle = digits;
            _btnStyleStd.Toggled = !digits;
            _btnStyleDigits.Toggled = digits;
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            var p = Theme.Current;
            _preview.Tag = null;
            string pattern = _patternBox.Text;
            string err;
            if (!NovelTools.ValidateChapterPattern(pattern, out err))
            {
                _preview.Text = err;
                _preview.ForeColor = p.FindNoMatch;
                return;
            }
            try
            {
                var rx = NovelTools.TryBuildRegex(pattern);
                if (rx == null || !rx.IsMatch("第12章 初遇") && !rx.IsMatch("第108回 归来"))
                {
                    _preview.Text = "当前规则没有匹配示例“第12章 初遇 / 第108回 归来”。\n如果这就是你的章节格式，可以忽略；否则请检查规则中的括号是否圈住了数字部分。";
                    _preview.ForeColor = p.TextSecondary;
                    return;
                }
            }
            catch { }
            var res = NovelTools.ConvertChapterNumbers("第12章 初遇\n第108回 归来", pattern, false, _digitStyle);
            if (res.Affected == 0)
            {
                var res2 = NovelTools.ConvertChapterNumbers("第十二章 初遇\n第一百零八回 归来", pattern, true, _digitStyle);
                if (res2.Affected > 0)
                {
                    _preview.Text = "示例：" + res2.Text.Replace("\n", "　　") + "（汉字 → 阿拉伯数字）";
                    _preview.ForeColor = p.TextPrimary;
                }
                else
                {
                    _preview.Text = "当前规则可以匹配示例行，但括号内没有可转换的数字。\n请确认第 1 个括号圈住的是章节序号部分。";
                    _preview.ForeColor = p.TextSecondary;
                }
                return;
            }
            _preview.Text = "示例：" + res.Text.Replace("\n", "　　") + "（阿拉伯数字 → 汉字）";
            _preview.ForeColor = p.TextPrimary;
        }

        private void TryAccept()
        {
            string indent = _indentBox.Text;
            if (string.IsNullOrEmpty(indent) || indent.IndexOf('\n') >= 0 || indent.IndexOf('\r') >= 0)
            {
                _preview.Tag = "indent";
                _preview.Text = "缩进字符不能为空，也不能包含换行。默认是两个全角空格（　　）。";
                _preview.ForeColor = Theme.Current.FindNoMatch;
                _indentBox.Focus();
                _indentBox.SelectAll();
                return;
            }
            string pattern = (_patternBox.Text ?? "").Trim();
            string err;
            if (!NovelTools.ValidateChapterPattern(pattern, out err))
            {
                _preview.Tag = null;
                _preview.Text = err;
                _preview.ForeColor = Theme.Current.FindNoMatch;
                _patternBox.Focus();
                _patternBox.SelectAll();
                return;
            }
            IndentText = indent;
            ChapterPattern = pattern;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>对比设置：左右对比起始行（可一键取窗格光标行）与模糊度（0–100）。</summary>
    public sealed class CompareSettingsDialog : Form
    {
        private readonly TextBox _leftBox;
        private readonly TextBox _rightBox;
        private readonly TrackBar _fuzzBar;
        private readonly Label _fuzzValue;
        private readonly Label _fuzzDesc;
        private readonly Label _error;
        private readonly FlatButton _btnPickLeft;
        private readonly FlatButton _btnPickRight;
        private readonly FlatButton _btnReset;
        private readonly FlatButton _btnCancel;
        private readonly FlatButton _btnOk;
        private readonly int _leftCount;
        private readonly int _rightCount;
        private readonly int _leftCaretLine;
        private readonly int _rightCaretLine;

        public int LeftLine { get; private set; }
        public int RightLine { get; private set; }
        public int Fuzziness { get; private set; }

        public CompareSettingsDialog(int leftLine, int rightLine, int leftCount, int rightCount,
            int leftCaretLine, int rightCaretLine, int fuzziness)
        {
            var p = Theme.Current;
            _leftCount = Math.Max(1, leftCount);
            _rightCount = Math.Max(1, rightCount);
            _leftCaretLine = Math.Max(1, Math.Min(_leftCount, leftCaretLine));
            _rightCaretLine = Math.Max(1, Math.Min(_rightCount, rightCaretLine));
            LeftLine = Math.Max(1, Math.Min(_leftCount, leftLine));
            RightLine = Math.Max(1, Math.Min(_rightCount, rightLine));
            Fuzziness = Math.Max(0, Math.Min(100, fuzziness));

            Text = "对比设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = p.PanelBg; ForeColor = p.TextPrimary;
            Font = UiFonts.Get(9.5f);
            ClientSize = new Size(Ui.Px(620), Ui.Px(456));
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            int W = ClientSize.Width, H = ClientSize.Height;
            int margin = Ui.Px(24), contentW = W - margin * 2;

            // ---------------- 对比起始点 ----------------
            Controls.Add(DialogUi.Section("对比起始点", margin, Ui.Px(16), contentW));
            Controls.Add(DialogUi.Text("只对比起始行及之后的内容；起点之前的文字仍保留在窗格中，但不参与对比、不会标出差异。", 8.8f, p.TextSecondary,
                margin, Ui.Px(44), contentW, Ui.Px(22)));

            int rowH = Ui.Px(28);
            Controls.Add(DialogUi.Text("左窗格起始行", 9f, p.TextPrimary, margin, Ui.Px(80), Ui.Px(96), rowH));
            _leftBox = DialogUi.Box(LeftLine.ToString(), Ui.Px(126), Ui.Px(77), Ui.Px(76), rowH);
            Controls.Add(_leftBox);
            Controls.Add(DialogUi.Text("（共 " + _leftCount + " 行）", 8.8f, p.TextSecondary, Ui.Px(210), Ui.Px(80), Ui.Px(110), rowH));
            _btnPickLeft = new FlatButton { Text = "取左窗格光标行", Font = UiFonts.Get(9f) };
            _btnPickLeft.SetBounds(Ui.Px(328), Ui.Px(77), Ui.Px(134), Ui.Px(28));
            _btnPickLeft.Clicked += () => { _leftBox.Text = _leftCaretLine.ToString(); _leftBox.Focus(); _leftBox.SelectAll(); };
            Controls.Add(_btnPickLeft);

            Controls.Add(DialogUi.Text("右窗格起始行", 9f, p.TextPrimary, margin, Ui.Px(118), Ui.Px(96), rowH));
            _rightBox = DialogUi.Box(RightLine.ToString(), Ui.Px(126), Ui.Px(115), Ui.Px(76), rowH);
            Controls.Add(_rightBox);
            Controls.Add(DialogUi.Text("（共 " + _rightCount + " 行）", 8.8f, p.TextSecondary, Ui.Px(210), Ui.Px(118), Ui.Px(110), rowH));
            _btnPickRight = new FlatButton { Text = "取右窗格光标行", Font = UiFonts.Get(9f) };
            _btnPickRight.SetBounds(Ui.Px(328), Ui.Px(115), Ui.Px(134), Ui.Px(28));
            _btnPickRight.Clicked += () => { _rightBox.Text = _rightCaretLine.ToString(); _rightBox.Focus(); _rightBox.SelectAll(); };
            Controls.Add(_btnPickRight);

            Controls.Add(DialogUi.Text("左右起始行可以不同（例如修订稿删掉了开头一段，可分别定位到正文开始处）。", 8.5f, p.TextSecondary,
                margin, Ui.Px(152), contentW, Ui.Px(20)));

            Controls.Add(DialogUi.Separator(margin, Ui.Px(182), contentW, p.Border));

            // ---------------- 模糊度 ----------------
            Controls.Add(DialogUi.Section("对比模糊度", margin, Ui.Px(192), contentW));
            _fuzzBar = new TrackBar
            {
                Minimum = 0, Maximum = 100, TickFrequency = 10, SmallChange = 1, LargeChange = 10,
                Value = Fuzziness, AutoSize = false, BackColor = p.PanelBg,
                TabStop = true
            };
            _fuzzBar.SetBounds(margin, Ui.Px(218), Ui.Px(360), Ui.Px(36));
            Controls.Add(_fuzzBar);
            _fuzzValue = DialogUi.Text(Fuzziness.ToString(), 15f, p.Accent, true, Ui.Px(400), Ui.Px(216), Ui.Px(80), Ui.Px(38));
            Controls.Add(_fuzzValue);
            Controls.Add(DialogUi.Text("0 严格 · 100 宽松", 8.5f, p.TextSecondary, Ui.Px(480), Ui.Px(218), Ui.Px(118), Ui.Px(36)));
            _fuzzDesc = DialogUi.Text("", 9f, p.TextPrimary, margin, Ui.Px(260), contentW, Ui.Px(26));
            Controls.Add(_fuzzDesc);
            Controls.Add(DialogUi.Text(
                "越低：匹配越严格，只有较相似的行才判定为“修改”，其余显示为“仅左 / 仅右”。\n越高：匹配越宽松，更多行会被配对成“修改”并逐字标出差异。默认 50。",
                8.5f, p.TextSecondary, margin, Ui.Px(292), contentW, Ui.Px(40)));
            _fuzzBar.Scroll += (s, e) => UpdateFuzzText();

            _error = DialogUi.Text("", 8.8f, p.FindNoMatch, margin, Ui.Px(366), contentW, Ui.Px(22));
            Controls.Add(_error);

            // ---------------- 按钮 ----------------
            int by = H - Ui.Px(46), bh = Ui.Px(30);
            _btnReset = new FlatButton { Text = "恢复默认", Font = UiFonts.Get(9.5f) };
            _btnReset.SetBounds(margin, by, Ui.Px(96), bh);
            _btnCancel = new FlatButton { Text = "取消", Font = UiFonts.Get(9.5f) };
            _btnCancel.SetBounds(W - margin - Ui.Px(92) - Ui.Px(8) - Ui.Px(84), by, Ui.Px(84), bh);
            _btnOk = new FlatButton { Text = "确定", Style = FlatButton.ButtonStyle.Primary, Font = UiFonts.Get(9.5f) };
            _btnOk.SetBounds(W - margin - Ui.Px(92), by, Ui.Px(92), bh);
            _btnReset.Clicked += () =>
            {
                _leftBox.Text = "1";
                _rightBox.Text = "1";
                _fuzzBar.Value = 50;
                UpdateFuzzText();
                _error.Text = "";
            };
            _btnCancel.Clicked += () => { DialogResult = DialogResult.Cancel; Close(); };
            _btnOk.Clicked += TryAccept;
            Controls.Add(_btnReset); Controls.Add(_btnCancel); Controls.Add(_btnOk);

            _leftBox.TextChanged += (s, e) => _error.Text = "";
            _rightBox.TextChanged += (s, e) => _error.Text = "";

            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; DialogResult = DialogResult.Cancel; Close(); }
                else if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; TryAccept(); }
            };
            Shown += (s, e) => { _leftBox.Focus(); _leftBox.SelectAll(); };
            Paint += (s, e) => { using (var pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, 0, Width, 0); };
            UpdateFuzzText();
        }

        private void UpdateFuzzText()
        {
            int v = _fuzzBar.Value;
            _fuzzValue.Text = v.ToString();
            _fuzzDesc.Text = DescribeFuzziness(v);
        }

        public static string DescribeFuzziness(int v)
        {
            if (v < 0) v = 0; else if (v > 100) v = 100;
            int pct = (int)Math.Round(DiffEngine.PairThresholdFor(v) * 100);
            if (v == 50) return "当前：50（默认）· 相似度 ≥ " + pct + "% 的行配为“修改”，等长段落按顺序配对";
            if (v < 50) return "当前：" + v + "（较严格）· 相似度 ≥ " + pct + "% 的行才配为“修改”，其余按“仅左 / 仅右”显示";
            if (v >= 100) return "当前：100（最宽松）· 任意两段差异行都可能被配对并逐字标出差异";
            return "当前：" + v + "（较宽松）· 相似度 ≥ " + pct + "% 的行即可配为“修改”";
        }

        private void TryAccept()
        {
            int ll, rl;
            if (!int.TryParse((_leftBox.Text ?? "").Trim(), out ll) || ll < 1 || ll > _leftCount)
            {
                _error.Text = "左窗格起始行请输入 1 到 " + _leftCount + " 之间的整数。";
                _leftBox.Focus(); _leftBox.SelectAll();
                return;
            }
            if (!int.TryParse((_rightBox.Text ?? "").Trim(), out rl) || rl < 1 || rl > _rightCount)
            {
                _error.Text = "右窗格起始行请输入 1 到 " + _rightCount + " 之间的整数。";
                _rightBox.Focus(); _rightBox.SelectAll();
                return;
            }
            LeftLine = ll;
            RightLine = rl;
            Fuzziness = _fuzzBar.Value;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    internal static class DialogUi
    {
        public static Label Section(string text, int x, int y, int w)
        {
            return Text(text, 10.5f, Theme.Current.Accent, true, x, y, w, Ui.Px(22));
        }

        public static Label Text(string text, float size, Color color, int x, int y, int w, int h)
        {
            return Text(text, size, color, false, x, y, w, h);
        }

        public static Label Text(string text, float size, Color color, bool bold, int x, int y, int w, int h)
        {
            var lbl = new Label
            {
                Text = text ?? "",
                AutoSize = false,
                Font = UiFonts.Get(size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = color,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            lbl.SetBounds(x, y, w, h);
            return lbl;
        }

        public static TextBox Box(string text, int x, int y, int w, int h)
        {
            var p = Theme.Current;
            var box = new TextBox
            {
                Text = text ?? "",
                Font = UiFonts.Get(10.5f),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = p.InputBg,
                ForeColor = p.TextPrimary
            };
            box.SetBounds(x, y, w, h);
            return box;
        }

        public static Panel Separator(int x, int y, int w, Color color)
        {
            return new Panel { BackColor = color, TabStop = false, Bounds = new Rectangle(x, y, w, Math.Max(1, Ui.Px(1))) };
        }
    }
}
