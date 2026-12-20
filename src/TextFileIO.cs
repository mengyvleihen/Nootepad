using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Nootepad
{
    public sealed class TextEncodingInfo
    {
        public string Key;
        public string DisplayName;
        public Encoding Enc;          // 用于保存（不抛异常）
        public Encoding StrictEnc;    // 用于校验能否编码
        public byte[] Preamble;

        public static readonly TextEncodingInfo Utf8 = new TextEncodingInfo
        {
            Key = "utf-8", DisplayName = "UTF-8",
            Enc = new UTF8Encoding(false, false),
            StrictEnc = new UTF8Encoding(false, true),
            Preamble = new byte[0]
        };
        public static readonly TextEncodingInfo Utf8Bom = new TextEncodingInfo
        {
            Key = "utf-8-bom", DisplayName = "UTF-8 BOM",
            Enc = new UTF8Encoding(false, false),
            StrictEnc = new UTF8Encoding(false, true),
            Preamble = new byte[] { 0xEF, 0xBB, 0xBF }
        };
        public static readonly TextEncodingInfo Gb18030 = MakeAnsi("gb18030", "GB18030", 54936);
        public static readonly TextEncodingInfo Big5 = MakeAnsi("big5", "Big5", 950);
        public static readonly TextEncodingInfo Utf16Le = new TextEncodingInfo
        {
            Key = "utf-16le", DisplayName = "UTF-16 LE",
            Enc = Encoding.Unicode, StrictEnc = Encoding.Unicode,
            Preamble = new byte[] { 0xFF, 0xFE }
        };
        public static readonly TextEncodingInfo Utf16Be = new TextEncodingInfo
        {
            Key = "utf-16be", DisplayName = "UTF-16 BE",
            Enc = Encoding.BigEndianUnicode, StrictEnc = Encoding.BigEndianUnicode,
            Preamble = new byte[] { 0xFE, 0xFF }
        };
        public static readonly TextEncodingInfo Utf32Le = new TextEncodingInfo
        {
            Key = "utf-32le", DisplayName = "UTF-32 LE",
            Enc = Encoding.UTF32, StrictEnc = new UTF32Encoding(false, true, true),
            Preamble = new byte[] { 0xFF, 0xFE, 0x00, 0x00 }
        };
        public static readonly TextEncodingInfo Utf32Be = new TextEncodingInfo
        {
            Key = "utf-32be", DisplayName = "UTF-32 BE",
            Enc = new UTF32Encoding(true, false, false), StrictEnc = new UTF32Encoding(true, true, true),
            Preamble = new byte[] { 0x00, 0x00, 0xFE, 0xFF }
        };

        public static readonly TextEncodingInfo[] All =
        {
            Utf8, Utf8Bom, Gb18030, Big5, Utf16Le, Utf16Be, Utf32Le, Utf32Be
        };

        private static TextEncodingInfo MakeAnsi(string key, string name, int codePage)
        {
            try
            {
                return new TextEncodingInfo
                {
                    Key = key, DisplayName = name,
                    Enc = Encoding.GetEncoding(codePage),
                    StrictEnc = Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback),
                    Preamble = new byte[0]
                };
            }
            catch
            {
                return new TextEncodingInfo
                {
                    Key = key, DisplayName = name,
                    Enc = Encoding.GetEncoding(codePage),
                    StrictEnc = Encoding.GetEncoding(codePage),
                    Preamble = new byte[0]
                };
            }
        }

        public static TextEncodingInfo ByKey(string key)
        {
            foreach (var e in All) if (e.Key == key) return e;
            return Utf8;
        }

        public static TextEncodingInfo ByCodePage(int cp)
        {
            foreach (var e in All) if (e.Enc.CodePage == cp) return e;
            return Utf8;
        }

        public bool CanEncode(string text)
        {
            try { StrictEnc.GetBytes(text); return true; }
            catch { return false; }
        }

        public byte[] GetBytesWithPreamble(string text)
        {
            byte[] body = Enc.GetBytes(text);
            if (Preamble == null || Preamble.Length == 0) return body;
            byte[] result = new byte[Preamble.Length + body.Length];
            Buffer.BlockCopy(Preamble, 0, result, 0, Preamble.Length);
            Buffer.BlockCopy(body, 0, result, Preamble.Length, body.Length);
            return result;
        }
    }

    /// <summary>文本的行首偏移与字符/字数统计（纯函数，可在后台线程预计算，减轻打开时的界面线程负担）。</summary>
    public sealed class TextIndex
    {
        public int[] LineStarts;
        public int Chars;
        public int Words;

        public static TextIndex Build(string text)
        {
            text = text ?? "";
            int len = text.Length;
            var starts = new List<int>(Math.Max(16, len / 32 + 1));
            starts.Add(0);
            int chars = 0, words = 0;
            for (int i = 0; i < len; i++)
            {
                char c = text[i];
                if (c == '\n')
                {
                    starts.Add(i + 1);
                }
                else
                {
                    chars++;
                    if (!char.IsWhiteSpace(c)) words++;
                }
            }
            return new TextIndex { LineStarts = starts.ToArray(), Chars = chars, Words = words };
        }
    }

    public sealed class LoadedFile
    {
        public string Text;
        public TextEncodingInfo Encoding;
        public string Newline;
        public long ByteLength;
        /// <summary>与 Text 对应的行索引与统计，在后台加载线程中一并算好。</summary>
        public TextIndex Index;
    }

    public static class TextFileIO
    {
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <summary>按顺序读入整个文件（允许其他程序同时读写，减少大文件读取时的系统调用与缓冲开销）。</summary>
        private static byte[] ReadAllBytesFast(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan))
            {
                long len = fs.Length;
                if (len > int.MaxValue - 64) throw new IOException("文件过大（超过 2GB），暂不支持打开。");
                byte[] buf = new byte[len];
                int off = 0;
                while (off < buf.Length)
                {
                    int n = fs.Read(buf, off, buf.Length - off);
                    if (n <= 0) break;
                    off += n;
                }
                if (off != buf.Length) Array.Resize(ref buf, off);
                return buf;
            }
        }

        public static LoadedFile Load(string path)
        {
            byte[] bytes = ReadAllBytesFast(path);
            string text;
            TextEncodingInfo enc;

            if (StartsWith(bytes, 0xEF, 0xBB, 0xBF))
            {
                text = DecodeLenient(Encoding.UTF8, bytes, 3);
                enc = TextEncodingInfo.Utf8Bom;
            }
            else if (StartsWith(bytes, 0xFF, 0xFE, 0x00, 0x00))
            {
                text = DecodeLenient(TextEncodingInfo.Utf32Le.Enc, bytes, 4);
                enc = TextEncodingInfo.Utf32Le;
            }
            else if (StartsWith(bytes, 0x00, 0x00, 0xFE, 0xFF))
            {
                text = DecodeLenient(TextEncodingInfo.Utf32Be.Enc, bytes, 4);
                enc = TextEncodingInfo.Utf32Be;
            }
            else if (StartsWith(bytes, 0xFF, 0xFE))
            {
                text = DecodeLenient(Encoding.Unicode, bytes, 2);
                enc = TextEncodingInfo.Utf16Le;
            }
            else if (StartsWith(bytes, 0xFE, 0xFF))
            {
                text = DecodeLenient(Encoding.BigEndianUnicode, bytes, 2);
                enc = TextEncodingInfo.Utf16Be;
            }
            else if (bytes.Length == 0)
            {
                text = "";
                enc = TextEncodingInfo.Utf8;
            }
            else if (LooksUtf16(bytes, out bool littleEndian))
            {
                try
                {
                    var strict = littleEndian ? new UnicodeEncoding(false, false, true) : new UnicodeEncoding(true, false, true);
                    text = strict.GetString(bytes);
                    enc = littleEndian ? TextEncodingInfo.Utf16Le : TextEncodingInfo.Utf16Be;
                }
                catch
                {
                    text = DecodeNoBom(bytes, out enc);
                }
            }
            else
            {
                text = DecodeNoBom(bytes, out enc);
            }

            string newline;
            text = NormalizeNewlinesAndDetect(text, out newline);
            return new LoadedFile { Text = text, Encoding = enc, Newline = newline, ByteLength = bytes.Length, Index = TextIndex.Build(text) };
        }

        private static string DecodeNoBom(byte[] bytes, out TextEncodingInfo enc)
        {
            try
            {
                // 单次严格解码同时完成“UTF-8 校验 + 转字符串”，有效 UTF-8（绝大多数文件）只解码一遍
                string utf8 = StrictUtf8.GetString(bytes);
                enc = TextEncodingInfo.Utf8;
                return utf8;
            }
            catch (ArgumentException) { } // 含 DecoderFallbackException

            string gb = null, big5 = null;
            try { gb = TextEncodingInfo.Gb18030.StrictEnc.GetString(bytes); } catch { }
            try { big5 = TextEncodingInfo.Big5.StrictEnc.GetString(bytes); } catch { }

            if (gb != null && big5 != null)
            {
                int trad = ScoreTraditional(big5);
                int simp = ScoreSimplified(gb);
                // 繁体特征明显时才选择 Big5
                if (trad > simp + 2 && trad >= 3)
                {
                    enc = TextEncodingInfo.Big5;
                    return big5;
                }
                enc = TextEncodingInfo.Gb18030;
                return gb;
            }
            if (gb != null) { enc = TextEncodingInfo.Gb18030; return gb; }
            if (big5 != null) { enc = TextEncodingInfo.Big5; return big5; }

            enc = TextEncodingInfo.Utf8;
            return Encoding.UTF8.GetString(bytes);
        }

        private static bool LooksUtf16(byte[] b, out bool littleEndian)
        {
            littleEndian = true;
            int n = Math.Min(b.Length, 4096);
            if (n < 4 || (n & 1) != 0) n -= 1;
            if (n < 4) return false;
            int zeroEven = 0, zeroOdd = 0;
            for (int i = 0; i < n; i += 2)
            {
                if (b[i] == 0) zeroEven++;
                if (b[i + 1] == 0) zeroOdd++;
            }
            int pairs = n / 2;
            if (zeroOdd > pairs * 0.25 && zeroEven < pairs * 0.05) { littleEndian = true; return true; }
            if (zeroEven > pairs * 0.25 && zeroOdd < pairs * 0.05) { littleEndian = false; return true; }
            return false;
        }

        private static bool StartsWith(byte[] bytes, params byte[] prefix)
        {
            if (bytes.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++) if (bytes[i] != prefix[i]) return false;
            return true;
        }

        private static string DecodeLenient(Encoding enc, byte[] bytes, int offset)
        {
            return enc.GetString(bytes, offset, bytes.Length - offset);
        }

        public static string DetectDominantNewline(string text)
        {
            int crlf = 0, lf = 0, cr = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n') { crlf++; i++; }
                    else cr++;
                }
                else if (c == '\n') lf++;
            }
            if (crlf == 0 && lf == 0 && cr == 0) return "\r\n";
            if (crlf >= lf && crlf >= cr) return "\r\n";
            if (lf >= cr) return "\n";
            return "\r";
        }

        public static string NormalizeNewlines(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            if (text.IndexOf('\r') < 0) return text; // 已是 LF，无需重新分配
            char[] buf = new char[text.Length];
            int w = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                    buf[w++] = '\n';
                }
                else buf[w++] = c;
            }
            return w == text.Length ? text : new string(buf, 0, w);
        }

        /// <summary>单遍完成“识别主换行风格 + 归一化为 LF”：无 \r 时不分配新字符串，有 \r 时只分配一次。</summary>
        public static string NormalizeNewlinesAndDetect(string text, out string newline)
        {
            if (string.IsNullOrEmpty(text)) { newline = "\r\n"; return text ?? ""; }
            int lf = 0, crlf = 0, cr = 0;
            if (text.IndexOf('\r') < 0)
            {
                for (int i = text.IndexOf('\n'); i >= 0; i = text.IndexOf('\n', i + 1)) lf++;
                newline = lf > 0 ? "\n" : "\r\n";
                return text;
            }
            char[] buf = new char[text.Length];
            int w = 0;
            int n = text.Length;
            for (int i = 0; i < n; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    if (i + 1 < n && text[i + 1] == '\n') { crlf++; i++; }
                    else cr++;
                    buf[w++] = '\n';
                }
                else
                {
                    if (c == '\n') lf++;
                    buf[w++] = c;
                }
            }
            if (crlf >= lf && crlf >= cr) newline = "\r\n";
            else if (lf >= cr) newline = "\n";
            else newline = "\r";
            return w == text.Length ? text : new string(buf, 0, w);
        }

        public static void Save(string path, string normalizedText, TextEncodingInfo enc, string newline)
        {
            string outText = newline == "\n" ? normalizedText : normalizedText.Replace("\n", newline);
            byte[] data = enc.GetBytesWithPreamble(outText);
            File.WriteAllBytes(path, data);
        }

        public static string NewlineDisplay(string nl)
        {
            if (nl == "\n") return "LF";
            if (nl == "\r") return "CR";
            return "CRLF";
        }

        private const string SimplifiedMarkers = "这们为说时会对于来国个开关么样还进过发现实学觉让从没问间题经历风云龙剑谁爱与将无书车门见语话读写页点头体气万亿双边远运动战争军队师义亲惊险总结给终当该吗呢吧啊哦嗯";
        private const string TraditionalMarkers = "這們為說時會對於來國個開關麼樣還進過發現實學覺讓從沒問間題經歷風雲龍劍誰愛與將無書車門見語話讀寫頁點頭體氣萬億雙邊遠運動戰爭軍隊師義親驚險總結給終當該嗎呢吧啊哦嗯";

        private static int ScoreTraditional(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++) if (TraditionalMarkers.IndexOf(s[i]) >= 0) n++;
            return n;
        }

        private static int ScoreSimplified(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++) if (SimplifiedMarkers.IndexOf(s[i]) >= 0) n++;
            return n;
        }
    }
}
