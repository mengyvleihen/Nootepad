using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>通用输入对话框（转到行等场景）。</summary>
    public sealed class InputDialog : Form
    {
        private readonly TextBox _box;
        private readonly Label _error;
        private readonly Func<string, string> _validator;
        private readonly FlatButton _ok;
        private readonly FlatButton _cancel;

        public string Value { get { return _box.Text; } }

        public InputDialog(string title, string prompt, string initial, string hint, Func<string, string> validator)
        {
            _validator = validator;
            var p = Theme.Current;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = p.PanelBg; ForeColor = p.TextPrimary;
            Font = UiFonts.Get(9.5f);
            ClientSize = new Size(Ui.Px(400), Ui.Px(168));
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var lbl = new Label
            {
                Text = prompt, AutoSize = false, BackColor = p.PanelBg, ForeColor = p.TextPrimary,
                Font = UiFonts.Get(9.5f), TextAlign = ContentAlignment.MiddleLeft
            };
            lbl.SetBounds(Ui.Px(18), Ui.Px(16), ClientSize.Width - Ui.Px(36), Ui.Px(24));
            _box = new TextBox
            {
                Text = initial ?? "", Font = UiFonts.Get(10.5f), BorderStyle = BorderStyle.FixedSingle,
                BackColor = p.InputBg, ForeColor = p.TextPrimary
            };
            _box.SetBounds(Ui.Px(18), Ui.Px(46), ClientSize.Width - Ui.Px(36), Ui.Px(28));
            var hintLbl = new Label
            {
                Text = hint ?? "", AutoSize = false, BackColor = p.PanelBg, ForeColor = p.TextSecondary,
                Font = UiFonts.Get(8.5f), TextAlign = ContentAlignment.MiddleLeft
            };
            hintLbl.SetBounds(Ui.Px(18), Ui.Px(82), ClientSize.Width - Ui.Px(36), Ui.Px(20));
            _error = new Label
            {
                Text = "", AutoSize = false, BackColor = p.PanelBg, ForeColor = p.FindNoMatch,
                Font = UiFonts.Get(8.5f), TextAlign = ContentAlignment.MiddleLeft
            };
            _error.SetBounds(Ui.Px(18), Ui.Px(104), ClientSize.Width - Ui.Px(36), Ui.Px(18));
            _ok = new FlatButton { Text = "确定", Style = FlatButton.ButtonStyle.Primary, Font = UiFonts.Get(9.5f) };
            _cancel = new FlatButton { Text = "取消", Font = UiFonts.Get(9.5f) };
            _ok.SetBounds(ClientSize.Width - Ui.Px(18) - Ui.Px(84) - Ui.Px(8) - Ui.Px(84), Ui.Px(128), Ui.Px(84), Ui.Px(28));
            _cancel.SetBounds(ClientSize.Width - Ui.Px(18) - Ui.Px(84), Ui.Px(128), Ui.Px(84), Ui.Px(28));
            _ok.Clicked += () => TryAccept();
            _cancel.Clicked += () => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(lbl); Controls.Add(_box); Controls.Add(hintLbl); Controls.Add(_error); Controls.Add(_ok); Controls.Add(_cancel);

            _box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; TryAccept(); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; DialogResult = DialogResult.Cancel; Close(); }
            };
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
            Shown += (s, e) => { _box.Focus(); _box.SelectAll(); };
            Paint += (s, e) =>
            {
                using (var pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
            };
        }

        private void TryAccept()
        {
            string err = _validator != null ? _validator(_box.Text) : null;
            if (!string.IsNullOrEmpty(err))
            {
                _error.Text = err;
                _box.Focus();
                _box.SelectAll();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        public static string Show(IWin32Window owner, string title, string prompt, string initial, string hint, Func<string, string> validator)
        {
            using (var dlg = new InputDialog(title, prompt, initial, hint, validator))
            {
                return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.Value : null;
            }
        }
    }

    /// <summary>帮助 / 关于对话框：带格式的只读说明文本。</summary>
    public sealed class HelpDialog : Form
    {
        public HelpDialog(string title, string heading, string subtitle, bool showHelp)
        {
            var p = Theme.Current;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = p.PanelBg; ForeColor = p.TextPrimary;
            Font = UiFonts.Get(9.5f);
            ClientSize = showHelp ? new Size(Ui.Px(660), Ui.Px(610)) : new Size(Ui.Px(520), Ui.Px(370));
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var head = new Label
            {
                Text = heading, AutoSize = false, BackColor = p.PanelBg, ForeColor = p.TextPrimary,
                Font = UiFonts.Get(15f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft
            };
            head.SetBounds(Ui.Px(24), Ui.Px(18), ClientSize.Width - Ui.Px(48), Ui.Px(34));
            var sub = new Label
            {
                Text = subtitle, AutoSize = false, BackColor = p.PanelBg, ForeColor = p.TextSecondary,
                Font = UiFonts.Get(9f), TextAlign = ContentAlignment.MiddleLeft
            };
            sub.SetBounds(Ui.Px(24), Ui.Px(54), ClientSize.Width - Ui.Px(48), Ui.Px(22));
            Controls.Add(head); Controls.Add(sub);

            var rtb = new RichTextBox
            {
                BorderStyle = BorderStyle.None, ReadOnly = true, DetectUrls = false,
                BackColor = p.PanelBg, ForeColor = p.TextPrimary,
                Font = UiFonts.Get(9.5f), ScrollBars = RichTextBoxScrollBars.Vertical,
                TabStop = false
            };
            rtb.SetBounds(Ui.Px(24), Ui.Px(86), ClientSize.Width - Ui.Px(48), ClientSize.Height - Ui.Px(150));
            Controls.Add(rtb);

            if (showHelp)
            {
                Append(rtb, "快速上手", true, p.Accent);
                Append(rtb, "· 打开 1 份 TXT：只显示一个编辑窗格，和普通记事本一样编辑、保存。", false, p.TextPrimary);
                Append(rtb, "· 打开 2 份 TXT（多选、拖入两个文件，或对当前文件使用“打开对比文件”）：左右并排，自动对比。", false, p.TextPrimary);
                Append(rtb, "· 修改任一侧内容后会自动重新对比；按 Alt+↓ / Alt+↑ 或点击工具栏箭头可在差异间跳转。", false, p.TextPrimary);
                Append(rtb, "· 再次对比前建议先保存；标题栏与标签上的圆点表示文件已修改尚未保存。", false, p.TextPrimary);
                Append(rtb, "· 首页“最近打开”列表：单击可重新打开，在记录上点右键可把该条从最近打开中移除。", false, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "高亮颜色说明", true, p.Accent);
                Append(rtb, "· 浅绿色：该行仅左侧有（右侧缺失）；浅粉色：该行仅右侧有（右侧新增）。", false, p.TextPrimary);
                Append(rtb, "· 浅黄色：左右两侧都有这一行，但内容不同；行内更深的橙黄色片段是逐字比对出的具体差异。", false, p.TextPrimary);
                Append(rtb, "· 编辑器右侧的细长概览条按行位置显示所有差异，点击色条即可跳转。", false, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "对比设置：起始点与模糊度", true, p.Accent);
                Append(rtb, "· 菜单“对比 → 对比设置（起点与模糊度）…”：可指定左右窗格各自的对比起始行，起点之前的内容不参与对比（仍保留在文件中）；点击“取左/右窗格光标行”即可把当前光标所在行设为起点。也可以在任一窗格的光标所在行点右键，直接选“设为左/右窗格对比起始点”。", false, p.TextPrimary);
                Append(rtb, "· 对比模糊度 0–100：越低匹配越严格，只有较相似的行才判为“修改”，其余显示为“仅左 / 仅右”；越高越宽松，更多差异行会被配对成“修改”并逐字标出。默认 50。", false, p.TextPrimary);
                Append(rtb, "· 模糊度会保存在配置文件中，起始行按标签页生效；交换左右文件时起始行也随之交换。", false, p.TextPrimary);
                Append(rtb, "· 右键设置对比起始点：在任一窗格中把光标移到想要开始对比的行，点右键 → “设为左/右窗格对比起始点”。该行即成为该窗格的起始行并自动停在窗口上方约 1/4 处，方便对照起点前后的内容；右键菜单里的“取消…对比起始点”可恢复从第 1 行对比。左右两侧可分别设置不同的起始行。", false, p.TextPrimary);
                Append(rtb, "· 同步滚动（可在“查看 → 同步滚动”或工具栏按钮开关，状态保存在配置文件 SyncScroll 项，默认开）：开启时对比模式下无论在哪个窗格滚动（滚轮、滚动条、翻页键、方向键、点击切换焦点），另一侧都会立即同步滚到对应位置；即使滚动来自控件自身的自动滚动也有轮询兜底校正；编辑后或刚设置起始点时也会在重新对比完成后自动校正对齐。关闭后两窗格各自独立滚动，再次打开会立即对齐到当前活动窗格。", false, p.TextPrimary);
                Append(rtb, "· 底部模糊度快捷栏：双窗对比时，两窗格下方会多出一栏“模糊度”；拖动滑块（或点选后按方向键）即可实时调整模糊度并自动重新对比，其数值与含义和“对比设置”对话框、配置文件保持同步。", false, p.TextPrimary);
                Append(rtb, "· 分栏大小：拖动两窗格中间的分隔条可自由调整左右宽度（双击分隔条恢复默认）；分隔条最下方有两个小按钮——上方“同步两个窗口大小”让左右窗格等宽，下方“恢复默认两个窗口大小”恢复默认的左右各半。", false, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "小说校对工具（菜单“工具 → 小说校对工具”）", true, p.Accent);
                Append(rtb, "· 行首缩进：一键为段落添加或删除段首缩进（默认两个全角空格），可设置跳过章节标题行。", false, p.TextPrimary);
                Append(rtb, "· 段落空行：在相邻段落之间补一个空行，或删除所有空行把文章压缩成紧凑段落。", false, p.TextPrimary);
                Append(rtb, "· 章节序号：按可自定义的正则识别章节标题行，在汉字数字与阿拉伯数字之间互转（支持“规范读法 一百零五”和“逐位读法 一〇五”两种风格）。", false, p.TextPrimary);
                Append(rtb, "· 标点全半角：半角标点一键转成中文全角标点（英文引号自动配对为弯引号，三个点自动变省略号，小数与英文缩写中的符号保留）；全角字母、数字、符号一键转回半角（保留全角空格缩进）。", false, p.TextPrimary);
                Append(rtb, "· 单窗格时直接作用于当前文件；双窗对比时会弹出询问：选“是”把该操作同时应用到左右两个窗口内的文件，选“否”只处理当前活动窗口，选“取消”则不执行。有选区时只处理选区（行操作自动扩展到整行），无选区时处理全文；全部可用 Ctrl+Z 撤销，并在对比模式下自动重新对比。", false, p.TextPrimary);
                Append(rtb, "· 缩进字符、章节识别规则与数字风格通过“工具 → 小说校对工具 → 校对工具设置…”修改，并保存在配置文件中。", false, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "常用快捷键", true, p.Accent);
                string[,] keys =
                {
                    { "Ctrl+N / Ctrl+O", "新建标签页 / 打开文件（可多选）" },
                    { "Ctrl+Shift+O", "为当前文件打开对比文件" },
                    { "Ctrl+S / Ctrl+Shift+S", "保存 / 另存为" },
                    { "Ctrl+Z / Ctrl+Y", "撤销 / 重做" },
                    { "Ctrl+F / Ctrl+H / F3", "查找 / 替换 / 查找下一个（Shift+F3 上一个）" },
                    { "Ctrl+G", "转到指定行" },
                    { "Alt+↓ / Alt+↑", "下一处差异 / 上一处差异" },
                    { "F5", "立即重新对比当前标签页" },
                    { "F6", "在左右窗格之间切换焦点" },
                    { "Ctrl+Tab / Ctrl+Shift+Tab", "下一个 / 上一个标签页" },
                    { "Ctrl+加号 / Ctrl+减号 / Ctrl+0", "增大字号 / 减小字号 / 重置字号" },
                    { "Ctrl+W / Ctrl+P", "关闭当前标签页 / 打印" },
                    { "Ctrl+滚轮", "缩放字号（或滚动）" },
                };
                for (int i = 0; i < keys.GetLength(0); i++)
                {
                    Append(rtb, keys[i, 0], true, p.TextPrimary, Ui.Px(20));
                    Append(rtb, "    " + keys[i, 1], false, p.TextSecondary, 0);
                }
                Append(rtb, "");
                Append(rtb, "编码与换行符", true, p.Accent);
                Append(rtb, "· 自动识别 UTF-8、UTF-8 BOM、GB18030/GBK、Big5、UTF-16、UTF-32，并在标题条和状态栏显示。", false, p.TextPrimary);
                Append(rtb, "· 通过“工具 → 编码 / 换行符”可更改保存时使用的编码与换行符，保存后生效；原文件的编码和换行风格默认保持不变。", false, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "配置文件", true, p.Accent);
                Append(rtb, "· 所有设置（窗口位置、字体、字号、主题、自动换行、差异概览条等）保存在程序同目录的“" + AppConfig.ConfigFileName + "”中，可随程序一起拷贝。", false, p.TextPrimary);
            }
            else
            {
                Append(rtb, AppConfig.AppName + "  v1.3.1", true, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "一款为小说作者、编辑与校对人员设计的 Windows 文本校对工具。", false, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "· 只打开一份 TXT 时只有一个编辑窗格；同时打开两份时自动左右并排并对比。", false, p.TextPrimary);
                Append(rtb, "· 自动识别中英文常见编码与换行风格，支持查找替换、撤销重做、打印、拖放打开、最近文件（可右键移除）等完整编辑功能。", false, p.TextPrimary);
                Append(rtb, "· 内置小说校对工具：行首缩进、段落空行、章节序号汉字/数字互转（规则可自定义）、标点全半角转换；双窗对比时可选择同时应用到左右两个文件。", false, p.TextPrimary);
                Append(rtb, "· 对比辅助：在光标所在行点右键即可设为左/右窗格的对比起始点（起点行停在窗口上方约 1/4 处，可随时取消恢复从头对比）；模糊度 0–100 可调；两窗格下方提供模糊度快捷调节栏；上下滚动时左右两侧自动对齐（“查看 → 同步滚动”或工具栏按钮可开关，默认开）。", false, p.TextPrimary);
                Append(rtb, "· 分隔条底部提供一键同步两个窗口大小或恢复默认大小的按钮。", false, p.TextPrimary);
                Append(rtb, "· 针对超长文本优化：打开 3–5 MB 以上的大 TXT 不再卡顿，切换字号、自动换行同样快速完成。", false, p.TextPrimary);
                Append(rtb, "· 绿色单文件，基于 C# / .NET Framework 4.8（Windows 10/11 系统自带），无需安装 Python 或其他运行库。", false, p.TextPrimary);
                Append(rtb, "· 配置保存在程序同目录的“" + AppConfig.ConfigFileName + "”。", false, p.TextPrimary);
                Append(rtb, "");
                Append(rtb, "提示：按 F1 可查看完整使用说明与快捷键。", false, p.TextSecondary);
            }
            rtb.Select(0, 0);

            var btn = new FlatButton { Text = "关闭", Style = FlatButton.ButtonStyle.Primary, Font = UiFonts.Get(9.5f) };
            btn.SetBounds(ClientSize.Width - Ui.Px(24) - Ui.Px(88), ClientSize.Height - Ui.Px(48), Ui.Px(88), Ui.Px(30));
            btn.Clicked += () => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btn);
            AcceptButton = null;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); } };
            Paint += (s, e) => { using (var pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, 0, Width, 0); };
        }

        private static void Append(RichTextBox rtb, string text)
        {
            Append(rtb, text, false, Theme.Current.TextPrimary, 0);
        }

        private static void Append(RichTextBox rtb, string text, bool bold, Color color, int indent = 0)
        {
            int start = rtb.TextLength;
            rtb.AppendText(text + "\n");
            rtb.Select(start, text.Length + 1);
            rtb.SelectionFont = UiFonts.Get(bold ? 10f : 9.5f, bold ? FontStyle.Bold : FontStyle.Regular);
            rtb.SelectionColor = color;
            rtb.Select(rtb.TextLength, 0);
        }
    }
}
