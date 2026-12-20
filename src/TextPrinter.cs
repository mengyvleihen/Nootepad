using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>简单的纯文本打印（支持自动分页、页眉文件名与页码）。</summary>
    public sealed class TextPrinter
    {
        private readonly string _text;
        private readonly string _title;
        private readonly Font _bodyFont;
        private readonly Font _headerFont;
        private readonly Font _footerFont;
        private string _subtitle;
        private int _pos;
        private int _page;

        private TextPrinter(string text, string title, string subtitle)
        {
            _text = text ?? "";
            _title = title ?? "";
            _subtitle = subtitle ?? "";
            _bodyFont = new Font(UiFonts.UiFamily, 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            _headerFont = new Font(UiFonts.UiFamily, 9f, FontStyle.Bold, GraphicsUnit.Point);
            _footerFont = new Font(UiFonts.UiFamily, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
        }

        public static void Print(IWin32Window owner, EditorPane pane)
        {
            if (pane == null) return;
            var doc = pane.Document;
            var printer = new TextPrinter(pane.Text, doc.DisplayName, "编码：" + doc.Encoding.DisplayName + "　换行：" + TextFileIO.NewlineDisplay(doc.Newline));
            var pd = new PrintDocument { DocumentName = doc.DisplayName };
            pd.BeginPrint += (s, e) => { printer._pos = 0; printer._page = 0; };
            pd.PrintPage += printer.OnPrintPage;
            using (var dlg = new PrintDialog { Document = pd, UseEXDialog = true, AllowSomePages = true, AllowSelection = false })
            {
                try
                {
                    if (dlg.ShowDialog(owner) == DialogResult.OK) pd.Print();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(owner, "打印失败：" + ex.Message, "打印", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnPrintPage(object sender, PrintPageEventArgs e)
        {
            var g = e.Graphics;
            _page++;
            RectangleF mb = e.MarginBounds;
            float left = mb.Left, right = mb.Right, top = mb.Top, bottom = mb.Bottom;
            // 页眉
            using (var b = new SolidBrush(Color.FromArgb(60, 72, 88)))
            {
                g.DrawString(_title, _headerFont, b, left, top);
                var sfR = new StringFormat { Alignment = StringAlignment.Far };
                g.DrawString(_subtitle, _footerFont, b, new RectangleF(left, top + 1, right - left, 20), sfR);
                using (var pen = new Pen(Color.FromArgb(190, 198, 210)))
                    g.DrawLine(pen, left, top + 24, right, top + 24);
            }
            float y = top + 38;
            float footerH = 30;
            float limitY = bottom - footerH;
            float lineH = _bodyFont.GetHeight(g) + 3f;
            float width = right - left;
            var sf = StringFormat.GenericTypographic;
            sf.FormatFlags |= StringFormatFlags.NoWrap;
            using (var brush = new SolidBrush(Color.FromArgb(24, 28, 34)))
            {
                int len = _text.Length;
                int safety = 0;
                while (y + lineH <= limitY && _pos < len && safety++ < 100000)
                {
                    int nl = _text.IndexOf('\n', _pos);
                    int paraEnd = nl < 0 ? len : nl;
                    if (paraEnd == _pos)
                    {
                        // 空行
                        y += lineH;
                        _pos = nl < 0 ? len : _pos + 1;
                        continue;
                    }
                    // 找到本行能容纳的最大字符数（按字符贪心，适合无空格的中文文本）
                    int chunkStart = _pos;
                    int maxEnd = paraEnd;
                    // 先测整段剩余部分是否放得下
                    int remain = maxEnd - chunkStart;
                    string remainStr = _text.Substring(chunkStart, remain);
                    if (g.MeasureString(remainStr, _bodyFont, 100000, sf).Width <= width)
                    {
                        g.DrawString(remainStr, _bodyFont, brush, left, y, sf);
                        y += lineH;
                        _pos = nl < 0 ? len : nl + 1;
                        continue;
                    }
                    int lo = 1, hi = remain - 1, best = 1;
                    while (lo <= hi)
                    {
                        int mid = (lo + hi) >> 1;
                        float w = g.MeasureString(_text.Substring(chunkStart, mid), _bodyFont, 100000, sf).Width;
                        if (w <= width) { best = mid; lo = mid + 1; }
                        else hi = mid - 1;
                    }
                    // 不要把代理对拆开
                    if (best > 1 && char.IsHighSurrogate(_text[chunkStart + best - 1])) best--;
                    g.DrawString(_text.Substring(chunkStart, best), _bodyFont, brush, left, y, sf);
                    y += lineH;
                    _pos = chunkStart + best;
                }
            }
            // 页脚
            using (var b = new SolidBrush(Color.FromArgb(100, 110, 124)))
            {
                var sfC = new StringFormat { Alignment = StringAlignment.Center };
                g.DrawString("第 " + _page + " 页", _footerFont, b, new RectangleF(left, bottom - 18, right - left, 20), sfC);
            }
            e.HasMorePages = _pos < _text.Length;
        }
    }
}
