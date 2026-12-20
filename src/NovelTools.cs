using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Nootepad
{
    /// <summary>一次文本整理操作的结果：新文本 + 实际改动的行/处数量。</summary>
    public struct NovelOpResult
    {
        public string Text;
        public int Affected;
        public NovelOpResult(string text, int affected) { Text = text; Affected = affected; }
    }

    /// <summary>小说校对常用的纯文本整理工具：缩进、段间空行、章节序号、标点全半角。全部为纯函数，便于自测。</summary>
    public static class NovelTools
    {
        public const string DefaultIndent = "\u3000\u3000";
        public const string DefaultChapterPattern = @"^\s*第\s*([0-9０-９零〇○一二两三四五六七八九十百千万亿]+)\s*[章节回卷集部篇话幕]";

        // ------------------------------------------------------------------
        // 行首缩进
        // ------------------------------------------------------------------
        public static NovelOpResult AddIndent(string text, string indent, string chapterPattern, bool skipChapterLines)
        {
            text = text ?? "";
            if (string.IsNullOrEmpty(indent)) indent = DefaultIndent;
            var lines = text.Split('\n');
            Regex rx = skipChapterLines ? TryBuildRegex(chapterPattern) : null;
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0 || IsBlank(line)) continue;
                if (rx != null && IsChapterLine(line, rx)) continue;
                if (HasLeadingIndent(line)) continue; // 已有缩进，保持幂等，避免重复加
                lines[i] = indent + line;
                count++;
            }
            return new NovelOpResult(count == 0 ? text : string.Join("\n", lines), count);
        }

        public static NovelOpResult RemoveIndent(string text, string chapterPattern, bool skipChapterLines)
        {
            text = text ?? "";
            var lines = text.Split('\n');
            Regex rx = skipChapterLines ? TryBuildRegex(chapterPattern) : null;
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) continue;
                if (rx != null && IsChapterLine(line, rx)) continue;
                int k = 0;
                while (k < line.Length && IsIndentChar(line[k])) k++;
                if (k > 0)
                {
                    lines[i] = line.Substring(k);
                    count++;
                }
            }
            return new NovelOpResult(count == 0 ? text : string.Join("\n", lines), count);
        }

        private static bool IsIndentChar(char c)
        {
            return c == ' ' || c == '\t' || c == '\u3000' || c == '\u00A0' || c == '\u2002' || c == '\u2003';
        }

        private static bool HasLeadingIndent(string line)
        {
            return line.Length > 0 && (IsIndentChar(line[0]) || line[0] == '\uFEFF');
        }

        // ------------------------------------------------------------------
        // 段落空行
        // ------------------------------------------------------------------
        /// <summary>在相邻两行都有内容处补一个空行（已有空行处不再重复添加）。</summary>
        public static NovelOpResult AddBlankLines(string text)
        {
            text = text ?? "";
            if (text.Length == 0) return new NovelOpResult(text, 0);
            var lines = text.Split('\n');
            var outLines = new List<string>(lines.Length + 16);
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                outLines.Add(lines[i]);
                if (i + 1 < lines.Length && !IsBlank(lines[i]) && !IsBlank(lines[i + 1]))
                {
                    outLines.Add("");
                    count++;
                }
            }
            return count == 0 ? new NovelOpResult(text, 0) : new NovelOpResult(string.Join("\n", outLines), count);
        }

        /// <summary>删除所有空白行（保留文末换行符本身，不算作空行）。</summary>
        public static NovelOpResult RemoveBlankLines(string text)
        {
            text = text ?? "";
            if (text.Length == 0) return new NovelOpResult(text, 0);
            var lines = text.Split('\n');
            var outLines = new List<string>(lines.Length);
            int count = 0;
            int last = lines.Length - 1;
            for (int i = 0; i < lines.Length; i++)
            {
                bool trailingNewlineArtifact = i == last && lines[i].Length == 0;
                if (IsBlank(lines[i]) && !trailingNewlineArtifact)
                {
                    count++;
                    continue;
                }
                outLines.Add(lines[i]);
            }
            return count == 0 ? new NovelOpResult(text, 0) : new NovelOpResult(string.Join("\n", outLines), count);
        }

        // ------------------------------------------------------------------
        // 章节序号：汉字数字 <-> 阿拉伯数字
        // ------------------------------------------------------------------
        /// <summary>
        /// 逐行按正则 pattern 识别章节标题（第 1 个捕获组为数字部分；没有捕获组时用整段匹配），
        /// 每行只转换第一处匹配。toArabic=true 时汉字数字转阿拉伯数字，否则阿拉伯数字转汉字。
        /// </summary>
        public static NovelOpResult ConvertChapterNumbers(string text, string pattern, bool toArabic, bool digitStyle)
        {
            text = text ?? "";
            Regex rx = TryBuildRegex(pattern);
            if (rx == null) return new NovelOpResult(text, 0);
            var lines = text.Split('\n');
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) continue;
                Match m;
                try { m = rx.Match(line); }
                catch (RegexMatchTimeoutException) { continue; }
                if (!m.Success) continue;
                Group g = null;
                if (m.Groups.Count > 1 && m.Groups[1].Success && m.Groups[1].Length > 0) g = m.Groups[1];
                else if (m.Length > 0) g = m;
                if (g == null || g.Length <= 0) continue;

                string token = g.Value;
                int lead = 0, trail = 0;
                while (lead < token.Length && char.IsWhiteSpace(token[lead])) lead++;
                while (trail < token.Length - lead && char.IsWhiteSpace(token[token.Length - 1 - trail])) trail++;
                string core = token.Substring(lead, token.Length - lead - trail);
                if (core.Length == 0) continue;

                string converted = null;
                if (toArabic)
                {
                    if (ContainsChineseNumeral(core))
                    {
                        long v;
                        if (TryParseChinese(core, out v)) converted = v.ToString(CultureInfo.InvariantCulture);
                    }
                }
                else
                {
                    if (ContainsArabicDigit(core))
                    {
                        long v;
                        if (TryParseArabic(core, out v)) converted = ToChinese(v, digitStyle);
                    }
                }
                if (converted == null || converted == core) continue;
                string replacement = token.Substring(0, lead) + converted + token.Substring(token.Length - trail);
                lines[i] = line.Substring(0, g.Index) + replacement + line.Substring(g.Index + g.Length);
                count++;
            }
            return count == 0 ? new NovelOpResult(text, 0) : new NovelOpResult(string.Join("\n", lines), count);
        }

        private static bool ContainsChineseNumeral(string s)
        {
            foreach (char c in s)
            {
                if (ChineseDigit(c) >= 0 || IsChineseUnit(c)) return true;
            }
            return false;
        }

        private static bool ContainsArabicDigit(string s)
        {
            foreach (char c in s)
            {
                if (AsciiDigit(c) >= 0) return true;
            }
            return false;
        }

        private static bool IsChineseUnit(char c)
        {
            return c == '十' || c == '百' || c == '千' || c == '万' || c == '亿';
        }

        private static int AsciiDigit(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= '\uFF10' && c <= '\uFF19') return c - '\uFF10';
            return -1;
        }

        private static int ChineseDigit(char c)
        {
            switch (c)
            {
                case '零': case '〇': case '○': return 0;
                case '一': case '壹': return 1;
                case '二': case '两': case '贰': return 2;
                case '三': case '叁': return 3;
                case '四': case '肆': return 4;
                case '五': case '伍': return 5;
                case '六': case '陆': return 6;
                case '七': case '柒': return 7;
                case '八': case '捌': return 8;
                case '九': case '玖': return 9;
            }
            return -1;
        }

        public static bool TryParseArabic(string s, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length == 0 || s.Length > 12) return false;
            foreach (char c in s)
            {
                int d = AsciiDigit(c);
                if (d < 0) return false;
                value = value * 10 + d;
            }
            return true;
        }

        /// <summary>解析中文数字：支持规范读法（十二、一百零五、一万零三十）与逐位写法（一〇五、二〇二四）。</summary>
        public static bool TryParseChinese(string s, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length == 0 || s.Length > 16) return false;
            try
            {
                checked
                {
                    long total = 0, section = 0, number = 0;
                    bool hasNumber = false, any = false;
                    foreach (char c in s)
                    {
                        int d = ChineseDigit(c);
                        if (d >= 0)
                        {
                            any = true;
                            if (d == 0 && !hasNumber)
                            {
                                // 百/千/万之后的“零”只作占位，不拆开前面的连续数字
                                continue;
                            }
                            number = hasNumber ? number * 10 + d : d;
                            hasNumber = true;
                            continue;
                        }
                        int unit;
                        bool big;
                        switch (c)
                        {
                            case '十': unit = 10; big = false; break;
                            case '百': unit = 100; big = false; break;
                            case '千': unit = 1000; big = false; break;
                            case '万': unit = 10000; big = true; break;
                            case '亿': unit = 100000000; big = true; break;
                            default: return false;
                        }
                        any = true;
                        if (big)
                        {
                            if (hasNumber) section += number;
                            if (unit == 10000)
                            {
                                if (section == 0) section = 1;
                                total += section * 10000;
                                section = 0;
                            }
                            else
                            {
                                total = (total + section) * 100000000L;
                                section = 0;
                            }
                            number = 0;
                            hasNumber = false;
                        }
                        else
                        {
                            if (!hasNumber)
                            {
                                if (unit == 10) number = 1; // “十二”省略了“一”
                                else return false;
                            }
                            section += number * unit;
                            number = 0;
                            hasNumber = false;
                        }
                    }
                    if (!any) return false;
                    value = total + section + number;
                    return value >= 0 && value <= 999999999999L;
                }
            }
            catch (OverflowException)
            {
                value = 0;
                return false;
            }
        }

        /// <summary>阿拉伯数字转中文。digitStyle=true 时逐位读法（102 -> 一〇二），否则规范读法（102 -> 一百零二）。</summary>
        public static string ToChinese(long value, bool digitStyle)
        {
            if (value < 0) value = -value;
            if (digitStyle)
            {
                string dec = value.ToString(CultureInfo.InvariantCulture);
                var sb = new StringBuilder(dec.Length);
                foreach (char c in dec) sb.Append(c == '0' ? '〇' : "零一二三四五六七八九"[c - '0']);
                return sb.ToString();
            }
            if (value == 0) return "零";
            if (value >= 1000000000000L) return value.ToString(CultureInfo.InvariantCulture);
            var groups = new List<int>();
            long v = value;
            while (v > 0) { groups.Add((int)(v % 10000)); v /= 10000; }
            var res = new StringBuilder();
            bool zeroPending = false;
            for (int i = groups.Count - 1; i >= 0; i--)
            {
                int g = groups[i];
                if (g == 0)
                {
                    if (res.Length > 0) zeroPending = true;
                    continue;
                }
                if (res.Length > 0 && (zeroPending || g < 1000))
                {
                    if (res[res.Length - 1] != '零') res.Append('零');
                }
                res.Append(SectionToChinese(g));
                res.Append(ZhBigUnits[i]);
                zeroPending = false;
            }
            string s = res.ToString();
            if (s.StartsWith("一十", StringComparison.Ordinal)) s = s.Substring(1);
            return s;
        }

        private static readonly string[] ZhDigits = { "零", "一", "二", "三", "四", "五", "六", "七", "八", "九" };
        private static readonly string[] ZhUnits = { "", "十", "百", "千" };
        private static readonly string[] ZhBigUnits = { "", "万", "亿", "万亿" };

        private static string SectionToChinese(int section)
        {
            var sb = new StringBuilder();
            int pos = 0;
            bool zeroFlag = false;
            while (section > 0 && pos < ZhUnits.Length)
            {
                int d = section % 10;
                if (d == 0)
                {
                    if (!zeroFlag && sb.Length > 0) { sb.Insert(0, "零"); zeroFlag = true; }
                }
                else
                {
                    sb.Insert(0, ZhUnits[pos]);
                    sb.Insert(0, ZhDigits[d]);
                    zeroFlag = false;
                }
                pos++;
                section /= 10;
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // 标点 / 符号全半角转换
        // ------------------------------------------------------------------
        /// <summary>半角标点转中文全角标点（英文引号交替转成弯引号，三个及以上连续点转省略号，小数/版本号中的点保留）。</summary>
        public static NovelOpResult PunctuationToFullWidth(string text)
        {
            text = text ?? "";
            int n = text.Length;
            var sb = new StringBuilder(n + 8);
            int count = 0;
            bool dqOpen = true, sqOpen = true;
            for (int i = 0; i < n; i++)
            {
                char c = text[i];
                if (c == '\n' || c == '\r')
                {
                    sb.Append(c);
                    dqOpen = true; sqOpen = true;
                    continue;
                }
                if (c == '.')
                {
                    int run = 1;
                    while (i + run < n && text[i + run] == '.') run++;
                    if (run >= 3)
                    {
                        sb.Append("……");
                        i += run - 1;
                        count++;
                        continue;
                    }
                    // 3.14、v1.2、a.txt 这类夹在字母/数字之间的点保留
                    if (i > 0 && i + 1 < n && IsAsciiLetterOrDigit(text[i - 1]) && IsAsciiLetterOrDigit(text[i + 1]))
                    {
                        sb.Append('.');
                        continue;
                    }
                    sb.Append('。');
                    count++;
                    continue;
                }
                char r;
                switch (c)
                {
                    case ',':
                        if (i > 0 && i + 1 < n && AsciiDigit(text[i - 1]) >= 0 && AsciiDigit(text[i + 1]) >= 0)
                        {
                            sb.Append(',');
                            continue;
                        }
                        r = '，'; break;
                    case '!': r = '！'; break;
                    case '?': r = '？'; break;
                    case ':': r = '：'; break;
                    case ';': r = '；'; break;
                    case '(': r = '（'; break;
                    case ')': r = '）'; break;
                    case '[': r = '【'; break;
                    case ']': r = '】'; break;
                    case '{': r = '｛'; break;
                    case '}': r = '｝'; break;
                    case '<': r = '《'; break;
                    case '>': r = '》'; break;
                    case '~': r = '～'; break;
                    case '"':
                        r = dqOpen ? '“' : '”';
                        dqOpen = !dqOpen;
                        break;
                    case '\'':
                        if (i > 0 && i + 1 < n && IsAsciiLetter(text[i - 1]) && IsAsciiLetter(text[i + 1]))
                        {
                            sb.Append('\''); // 英文缩写 don't 中的撇号保留
                            continue;
                        }
                        r = sqOpen ? '‘' : '’';
                        sqOpen = !sqOpen;
                        break;
                    default:
                        sb.Append(c);
                        continue;
                }
                sb.Append(r);
                count++;
            }
            return count == 0 ? new NovelOpResult(text, 0) : new NovelOpResult(sb.ToString(), count);
        }

        /// <summary>全角字母、数字、符号（U+FF01–U+FF5E）转回半角 ASCII；保留全角空格 U+3000（段落缩进）。</summary>
        public static NovelOpResult FullWidthToHalfWidth(string text)
        {
            text = text ?? "";
            var sb = new StringBuilder(text.Length);
            int count = 0;
            foreach (char c in text)
            {
                if (c >= '\uFF01' && c <= '\uFF5E')
                {
                    sb.Append((char)(c - 0xFEE0));
                    count++;
                }
                else sb.Append(c);
            }
            return count == 0 ? new NovelOpResult(text, 0) : new NovelOpResult(sb.ToString(), count);
        }

        private static bool IsAsciiLetter(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        }

        private static bool IsAsciiLetterOrDigit(char c)
        {
            return IsAsciiLetter(c) || (c >= '0' && c <= '9');
        }

        // ------------------------------------------------------------------
        // 公共辅助
        // ------------------------------------------------------------------
        public static Regex TryBuildRegex(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern)) pattern = DefaultChapterPattern;
            try
            {
                return new Regex(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(300));
            }
            catch
            {
                return null;
            }
        }

        public static bool ValidateChapterPattern(string pattern, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(pattern))
            {
                error = "章节识别规则不能为空。";
                return false;
            }
            try
            {
                var rx = new Regex(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(300));
                // 触发一次匹配，确保规则不会立刻超时
                rx.IsMatch("第12章 初遇");
                return true;
            }
            catch (ArgumentException ex)
            {
                error = "正则表达式无效：" + ex.Message;
                return false;
            }
            catch (RegexMatchTimeoutException)
            {
                error = "正则表达式过于复杂，匹配超时。";
                return false;
            }
        }

        private static bool IsChapterLine(string line, Regex rx)
        {
            try { return rx.IsMatch(line); }
            catch (RegexMatchTimeoutException) { return false; }
        }

        private static bool IsBlank(string line)
        {
            if (string.IsNullOrEmpty(line)) return true;
            for (int i = 0; i < line.Length; i++) if (!char.IsWhiteSpace(line[i])) return false;
            return true;
        }
    }
}
