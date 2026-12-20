using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Nootepad
{
    internal static class SelfTests
    {
        public static int Run(string outPath)
        {
            var sb = new StringBuilder();
            int passed = 0, failed = 0;
            Action<string, Action> test = (name, body) =>
            {
                try
                {
                    body();
                    passed++;
                    sb.AppendLine("PASS  " + name);
                }
                catch (Exception ex)
                {
                    failed++;
                    sb.AppendLine("FAIL  " + name + " :: " + ex.Message);
                }
            };

            test("exact equal", () =>
            {
                var d = DiffEngine.Compute("a\nb\nc", "a\nb\nc", false);
                Assert(d.Hunks.Count == 0 && d.Identical, "identical should have no hunks");
                Assert(d.AlignBlocks.Count == 1 && d.AlignBlocks[0].Equal, "single equal block");
            });
            test("single modified line", () =>
            {
                var d = DiffEngine.Compute("a\nb\nc", "a\nx\nc", false);
                Assert(d.Hunks.Count == 1, "hunks=" + d.Hunks.Count);
                Assert(d.ModifiedLines == 1 && d.LeftOnlyLines == 0 && d.RightOnlyLines == 0, "counts");
                Assert(d.LeftMarks[1] != null && d.LeftMarks[1].Kind == LineDiffKind.Modified, "left kind");
                Assert(d.RightMarks[1] != null && d.RightMarks[1].Kind == LineDiffKind.Modified, "right kind");
                Assert(d.LeftMarks[1].Fragments != null && d.LeftMarks[1].Fragments.Length == 1
                    && d.LeftMarks[1].Fragments[0].Start == 0 && d.LeftMarks[1].Fragments[0].Length == 1, "left frag");
            });
            test("pure insert", () =>
            {
                var d = DiffEngine.Compute("a\nb", "a\nb\nc", false);
                Assert(d.Hunks.Count == 1, "one hunk");
                Assert(d.RightOnlyLines == 1 && d.RightMarks[2].Kind == LineDiffKind.OnlyRight, "right only");
                Assert(d.LeftMarks[0] == null && d.LeftMarks[1] == null, "left unmarked");
            });
            test("pure delete", () =>
            {
                var d = DiffEngine.Compute("a\nb\nc", "a\nc", false);
                Assert(d.Hunks.Count == 1 && d.LeftOnlyLines == 1 && d.LeftMarks[1].Kind == LineDiffKind.OnlyLeft, "left only");
                Assert(d.RightMarks[0] == null && d.RightMarks[1] == null, "right unmarked");
            });
            test("intraline fragments", () =>
            {
                var d = DiffEngine.Compute("今天天气很好", "今天天气不好", false);
                var lf = d.LeftMarks[0].Fragments;
                var rf = d.RightMarks[0].Fragments;
                Assert(lf.Length == 1 && lf[0].Start == 4 && lf[0].Length == 1, "left frag got " + DumpFrags(lf));
                Assert(rf.Length == 1 && rf[0].Start == 4 && rf[0].Length == 1, "right frag got " + DumpFrags(rf));
            });
            test("ignore whitespace", () =>
            {
                var strict = DiffEngine.Compute("a\n  b  \nc", "a\nb\nc", false);
                Assert(strict.Hunks.Count == 1, "strict differs");
                var loose = DiffEngine.Compute("a\n  b  \nc", "a\nb\nc", true);
                Assert(loose.Hunks.Count == 0, "loose should be equal, hunks=" + loose.Hunks.Count);
            });
            test("empty left vs text", () =>
            {
                var d = DiffEngine.Compute("", "第一行\n第二行\n第三行", false);
                Assert(d.Hunks.Count == 1 && d.RightOnlyLines == 3, "all right only");
                Assert(d.LeftMarks[0] == null, "empty left unmarked");
            });
            test("empty right vs text", () =>
            {
                var d = DiffEngine.Compute("第一行\n第二行", "", false);
                Assert(d.Hunks.Count == 1 && d.LeftOnlyLines == 2, "all left only");
            });
            test("both empty", () =>
            {
                var d = DiffEngine.Compute("", "", false);
                Assert(d.Hunks.Count == 0, "empty equal");
            });
            test("both empty ignored ws", () =>
            {
                var d = DiffEngine.Compute("   ", "  ", true);
                Assert(d.Hunks.Count == 0, "whitespace-only equal when ignored");
            });
            test("unequal block alignment", () =>
            {
                var left = "第一章\n他走进房间，看见桌上放着一封信。\n他拿起信读了起来。\n窗外下着雨。\n";
                var right = "第一章\n他走进房间，看见桌上放着一封旧信。\n窗外下着雨。\n他拿起信读了起来。\n";
                var d = DiffEngine.Compute(left, right, false);
                Assert(d.Hunks.Count >= 1, "has hunks");
                Assert(d.LeftLineCount == 5 && d.RightLineCount == 5, "line counts");
            });
            test("random structural fuzz", () =>
            {
                var rnd = new Random(20261220);
                string[] vocab = { "第一段", "第二段", "第三段", "第四段", "", "   ", "第一章 初遇", "他走了进去。", "她笑了。", "天地玄黄", "宇宙洪荒", "abc", "abc " };
                for (int iter = 0; iter < 400; iter++)
                {
                    int n = rnd.Next(0, 25), m = rnd.Next(0, 25);
                    var la = new List<string>();
                    for (int i = 0; i < n; i++) la.Add(Mutate(vocab[rnd.Next(vocab.Length)], rnd));
                    var rb = new List<string>();
                    for (int j = 0; j < m; j++) rb.Add(Mutate(vocab[rnd.Next(vocab.Length)], rnd));
                    string lt = string.Join("\n", la);
                    string rt = string.Join("\n", rb);
                    bool iws = rnd.Next(2) == 0;
                    var d = DiffEngine.Compute(lt, rt, iws);
                    try { Validate(d, lt, rt, iws, "fuzz#" + iter); }
                    catch (Exception ex) { throw new Exception(ex.Message + " || iws=" + iws + " L=[" + lt.Replace("\n", "\\n") + "] R=[" + rt.Replace("\n", "\\n") + "]"); }
                }
            });
            test("random real-ish blocks", () =>
            {
                var rnd = new Random(77);
                for (int iter = 0; iter < 120; iter++)
                {
                    var la = new List<string>();
                    var rb = new List<string>();
                    for (int i = 0; i < 30; i++)
                    {
                        string line = "段落" + i + "：他走进房间，看见桌上放着第" + i + "封信，窗外下着雨。";
                        la.Add(line);
                        rb.Add(line);
                    }
                    for (int k = 0; k < 5; k++)
                    {
                        int i = rnd.Next(rb.Count);
                        int op = rnd.Next(4);
                        if (op == 0) rb[i] = rb[i].Replace("雨", "雪");
                        else if (op == 1) rb.Insert(i, "新增段落" + k + "：这是新加的一句话。");
                        else if (op == 2) rb.RemoveAt(i);
                        else rb[i] = rb[i] + "（修订）";
                    }
                    string lt = string.Join("\n", la), rt = string.Join("\n", rb);
                    var d = DiffEngine.Compute(lt, rt, false);
                    Validate(d, lt, rt, false, "real#" + iter);
                }
            });
            test("large mostly-equal file", () =>
            {
                var sbL = new StringBuilder();
                var sbR = new StringBuilder();
                for (int i = 0; i < 20000; i++) { sbL.Append("第" + i + "段 内容内容内容。\n"); sbR.Append("第" + i + "段 内容内容内容。\n"); }
                sbR.Replace("第100段 内容内容内容。", "第100段 内容内容内容！修改版");
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var d = DiffEngine.Compute(sbL.ToString(), sbR.ToString(), false);
                sw.Stop();
                Validate(d, sbL.ToString(), sbR.ToString(), false, "large");
                Assert(sw.ElapsedMilliseconds < 5000, "too slow: " + sw.ElapsedMilliseconds);
                sb.AppendLine("      (large diff ms=" + sw.ElapsedMilliseconds + ")");
            });
            test("encoding roundtrips", () =>
            {
                string dir = Path.Combine(Path.GetTempPath(), "sc_selftest_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    string simp = "第一章 初遇\n这是一个很长的小说章节，主角走进了房间，发现桌上放着一封信。\n他拿起信，慢慢地读了起来。\n";
                    string trad = "第一章 初遇\n這是一個很長的小說章節，主角走進了房間，發現桌上放著一封信。\n他拿起信，慢慢地讀了起來。\n";
                    var cases = new[]
                    {
                        new { Name = "utf8.txt", Enc = TextEncodingInfo.Utf8, Text = simp, Nl = "\n" },
                        new { Name = "utf8bom.txt", Enc = TextEncodingInfo.Utf8Bom, Text = simp, Nl = "\r\n" },
                        new { Name = "gb.txt", Enc = TextEncodingInfo.Gb18030, Text = simp, Nl = "\r\n" },
                        new { Name = "big5.txt", Enc = TextEncodingInfo.Big5, Text = trad, Nl = "\r\n" },
                        new { Name = "u16le.txt", Enc = TextEncodingInfo.Utf16Le, Text = simp, Nl = "\r\n" },
                        new { Name = "u16be.txt", Enc = TextEncodingInfo.Utf16Be, Text = simp, Nl = "\n" },
                    };
                    foreach (var c in cases)
                    {
                        string p = Path.Combine(dir, c.Name);
                        string norm = TextFileIO.NormalizeNewlines(c.Text);
                        TextFileIO.Save(p, norm, c.Enc, c.Nl);
                        var loaded = TextFileIO.Load(p);
                        Assert(loaded.Text == norm, c.Name + " text mismatch");
                        Assert(loaded.Encoding.Key == c.Enc.Key, c.Name + " encoding detected " + loaded.Encoding.Key + " expected " + c.Enc.Key);
                        Assert(loaded.Newline == c.Nl, c.Name + " newline detected " + TextFileIO.NewlineDisplay(loaded.Newline) + " expected " + TextFileIO.NewlineDisplay(c.Nl));
                    }
                    // 无 BOM 的 GBK 与 Big5 自动识别
                    var gb = TextFileIO.Load(Path.Combine(dir, "gb.txt"));
                    Assert(gb.Encoding.Key == "gb18030", "gb auto detect got " + gb.Encoding.Key);
                    var b5 = TextFileIO.Load(Path.Combine(dir, "big5.txt"));
                    Assert(b5.Encoding.Key == "big5", "big5 auto detect got " + b5.Encoding.Key);
                    // ASCII only -> UTF-8
                    string ascii = Path.Combine(dir, "ascii.txt");
                    File.WriteAllText(ascii, "hello world\r\nsecond line", Encoding.ASCII);
                    var a = TextFileIO.Load(ascii);
                    Assert(a.Encoding.Key == "utf-8" && a.Newline == "\r\n", "ascii detect");
                }
                finally
                {
                    try { Directory.Delete(dir, true); } catch { }
                }
            });
            test("encoding encode check", () =>
            {
                Assert(TextEncodingInfo.Gb18030.CanEncode("中文测试"), "gb can encode chinese");
                Assert(TextEncodingInfo.Gb18030.CanEncode("中文😀"), "gb18030 maps all unicode");
                Assert(!TextEncodingInfo.Big5.CanEncode("中文😀"), "big5 cannot encode emoji");
                Assert(TextEncodingInfo.Utf8.CanEncode("中文😀"), "utf8 can encode emoji");
            });
            test("novel indent add/remove", () =>
            {
                const string src = "第一章 初遇\n他走进房间。\n她已经在了。\n\n结尾。";
                var add = NovelTools.AddIndent(src, NovelTools.DefaultIndent, NovelTools.DefaultChapterPattern, true);
                Assert(add.Text == "第一章 初遇\n　　他走进房间。\n　　她已经在了。\n\n　　结尾。", "indent add: " + add.Text.Replace("\n", "\\n"));
                Assert(add.Affected == 3, "indent add count " + add.Affected);
                var again = NovelTools.AddIndent(add.Text, NovelTools.DefaultIndent, NovelTools.DefaultChapterPattern, true);
                Assert(again.Affected == 0 && again.Text == add.Text, "indent add should be idempotent");
                var rem = NovelTools.RemoveIndent(add.Text, NovelTools.DefaultChapterPattern, true);
                Assert(rem.Text == src, "indent remove: " + rem.Text.Replace("\n", "\\n"));
                Assert(rem.Affected == 3, "indent remove count " + rem.Affected);
                var add2 = NovelTools.AddIndent(src, "　", NovelTools.DefaultChapterPattern, false);
                Assert(add2.Text.StartsWith("　第一章"), "indent without chapter skip");
            });
            test("novel blank lines add/remove", () =>
            {
                const string src = "第一章 初遇\n他走进房间。\n她已经在了。\n\n结尾。";
                var add = NovelTools.AddBlankLines(src);
                Assert(add.Text == "第一章 初遇\n\n他走进房间。\n\n她已经在了。\n\n结尾。", "blank add: " + add.Text.Replace("\n", "\\n"));
                Assert(add.Affected == 2, "blank add count " + add.Affected);
                var again = NovelTools.AddBlankLines(add.Text);
                Assert(again.Affected == 0, "blank add should be idempotent");
                var rem = NovelTools.RemoveBlankLines(add.Text);
                Assert(rem.Text == "第一章 初遇\n他走进房间。\n她已经在了。\n结尾。", "blank remove: " + rem.Text.Replace("\n", "\\n"));
                Assert(rem.Affected == 3, "blank remove count " + rem.Affected);
                var rem2 = NovelTools.RemoveBlankLines("a\n\nb\n");
                Assert(rem2.Text == "a\nb\n", "trailing newline kept: " + rem2.Text.Replace("\n", "\\n"));
            });
            test("chinese numerals", () =>
            {
                var cases = new Dictionary<string, long>
                {
                    { "零", 0 }, { "十", 10 }, { "十二", 12 }, { "二十", 20 }, { "二十二", 22 },
                    { "一百零五", 105 }, { "二百一十", 210 }, { "一千零一", 1001 }, { "一万零三十", 10030 },
                    { "一亿零五", 100000005 }, { "二〇二四", 2024 }, { "两", 2 }, { "一〇二", 102 }
                };
                foreach (var kv in cases)
                {
                    long v;
                    Assert(NovelTools.TryParseChinese(kv.Key, out v), "parse " + kv.Key);
                    Assert(v == kv.Value, kv.Key + " => " + v + " expected " + kv.Value);
                }
                Assert(!NovelTools.TryParseChinese("abc", out _), "invalid rejected");
                Assert(NovelTools.ToChinese(10, false) == "十", "10 => " + NovelTools.ToChinese(10, false));
                Assert(NovelTools.ToChinese(12, false) == "十二", "12 => " + NovelTools.ToChinese(12, false));
                Assert(NovelTools.ToChinese(20, false) == "二十", "20 => " + NovelTools.ToChinese(20, false));
                Assert(NovelTools.ToChinese(105, false) == "一百零五", "105 => " + NovelTools.ToChinese(105, false));
                Assert(NovelTools.ToChinese(110, false) == "一百一十", "110 => " + NovelTools.ToChinese(110, false));
                Assert(NovelTools.ToChinese(1001, false) == "一千零一", "1001 => " + NovelTools.ToChinese(1001, false));
                Assert(NovelTools.ToChinese(10030, false) == "一万零三十", "10030 => " + NovelTools.ToChinese(10030, false));
                Assert(NovelTools.ToChinese(100000005, false) == "一亿零五", "1e8+5 => " + NovelTools.ToChinese(100000005, false));
                Assert(NovelTools.ToChinese(102, true) == "一〇二", "102 digits => " + NovelTools.ToChinese(102, true));
            });
            test("chapter numeral conversion", () =>
            {
                const string src = "第12章 初遇\n第102回 归来\n正文第3段不变\n第〇五章 特殊";
                var toZh = NovelTools.ConvertChapterNumbers(src, NovelTools.DefaultChapterPattern, false, false);
                Assert(toZh.Text == "第十二章 初遇\n第一百零二回 归来\n正文第3段不变\n第〇五章 特殊", "to zh: " + toZh.Text.Replace("\n", "\\n"));
                Assert(toZh.Affected == 2, "to zh count " + toZh.Affected);
                var back = NovelTools.ConvertChapterNumbers(toZh.Text, NovelTools.DefaultChapterPattern, true, false);
                Assert(back.Text == "第12章 初遇\n第102回 归来\n正文第3段不变\n第5章 特殊", "to arabic: " + back.Text.Replace("\n", "\\n"));
                var digit = NovelTools.ConvertChapterNumbers("第12章 初遇\n第102回 归来", NovelTools.DefaultChapterPattern, false, true);
                Assert(digit.Text == "第一二章 初遇\n第一〇二回 归来", "digit style: " + digit.Text.Replace("\n", "\\n"));
                const string custom = @"^【第([零一二三四五六七八九十百0-9]+)回】";
                var c = NovelTools.ConvertChapterNumbers("【第一百零八回】标题\n普通行", custom, true, false);
                Assert(c.Text == "【第108回】标题\n普通行", "custom rule: " + c.Text.Replace("\n", "\\n"));
                var bad = NovelTools.ConvertChapterNumbers(src, "([", false, false);
                Assert(bad.Affected == 0 && bad.Text == src, "invalid regex untouched");
            });
            test("punctuation full/half width", () =>
            {
                var full = NovelTools.PunctuationToFullWidth("他说:\"你好,世界!\"\n等等...真的吗? 3.14 和 don't (笑) [注]");
                Assert(full.Text == "他说：“你好，世界！”\n等等……真的吗？ 3.14 和 don't （笑） 【注】", "full: " + full.Text.Replace("\n", "\\n"));
                var half = NovelTools.FullWidthToHalfWidth("ＡＢＣ１２３，！？（）　缩进");
                Assert(half.Text == "ABC123,!?()　缩进", "half: " + half.Text);
                Assert(half.Affected == 11, "half count " + half.Affected);
            });
            test("fuzziness affects pairing", () =>
            {
                const string lt = "甲乙丙丁\n天地玄黄\n宇宙洪荒";
                const string rt = "甲乙丙丁\n子丑寅卯\n宇宙洪荒";
                var strict = DiffEngine.Compute(lt, rt, false, 0);
                Assert(strict.ModifiedLines == 0 && strict.LeftOnlyLines == 1 && strict.RightOnlyLines == 1,
                    "strict counts: m=" + strict.ModifiedLines + " l=" + strict.LeftOnlyLines + " r=" + strict.RightOnlyLines);
                Validate(strict, lt, rt, false, "fuzzy0");
                var normal = DiffEngine.Compute(lt, rt, false, 50);
                Assert(normal.ModifiedLines == 1 && normal.LeftOnlyLines == 0 && normal.RightOnlyLines == 0, "normal counts");
                Validate(normal, lt, rt, false, "fuzzy50");
                var loose = DiffEngine.Compute(lt, rt, false, 100);
                Assert(loose.ModifiedLines == 1, "loose counts");
                Validate(loose, lt, rt, false, "fuzzy100");
                const string ul = "他走进房间，看见桌上放着一封信。\n窗外下着雨。";
                const string ur = "他走进房间，发现桌上放着一封旧信。";
                var us = DiffEngine.Compute(ul, ur, false, 0);
                Assert(us.ModifiedLines == 0 && us.LeftOnlyLines == 2 && us.RightOnlyLines == 1,
                    "unequal strict: m=" + us.ModifiedLines + " l=" + us.LeftOnlyLines + " r=" + us.RightOnlyLines);
                Validate(us, ul, ur, false, "unequal fuzzy0");
                var un = DiffEngine.Compute(ul, ur, false, 50);
                Assert(un.ModifiedLines == 1 && un.LeftOnlyLines == 1 && un.RightOnlyLines == 0,
                    "unequal normal: m=" + un.ModifiedLines + " l=" + un.LeftOnlyLines + " r=" + un.RightOnlyLines);
                Validate(un, ul, ur, false, "unequal fuzzy50");
            });
            test("compare start line", () =>
            {
                const string lt = "旧前言A\n旧前言B\n第一章\n内容相同\n结尾不同-原";
                const string rt = "新的前言\n第一章\n内容相同\n结尾不同-改";
                var d = DiffEngine.Compute(lt, rt, false, 50, 2, 1);
                Assert(d.StartLeftLine == 2 && d.StartRightLine == 1, "start props");
                Assert(d.LeftMarks[0] == null && d.LeftMarks[1] == null && d.RightMarks[0] == null, "prefix unmarked");
                Assert(d.Hunks.Count == 1, "hunks " + d.Hunks.Count);
                Assert(d.Hunks[0].LeftStart == 4 && d.Hunks[0].RightStart == 3, "hunk shifted " + d.Hunks[0].LeftStart + "/" + d.Hunks[0].RightStart);
                Assert(d.ModifiedLines == 1 && d.LeftOnlyLines == 0 && d.RightOnlyLines == 0, "counts");
                Assert(d.LeftMarks[4].Kind == LineDiffKind.Modified && d.RightMarks[3].Kind == LineDiffKind.Modified, "marks shifted");
                Validate(d, lt, rt, false, "start");
                const string sl = "前言A\n第一章\n内容";
                const string sr = "前言B\n第一章\n内容";
                var same = DiffEngine.Compute(sl, sr, false, 50, 1, 1);
                Assert(same.Identical && same.Hunks.Count == 0, "ignored prefix identical");
                Assert(same.MapLeftToRight(0, true) == 0 && same.MapLeftToRight(2, true) == 2, "prefix mapping");
                Validate(same, sl, sr, false, "start identical");
                var clamp = DiffEngine.Compute(lt, rt, false, 50, 999, 999);
                Assert(clamp.StartLeftLine == 4 && clamp.StartRightLine == 3, "clamped start " + clamp.StartLeftLine + "/" + clamp.StartRightLine);
                Validate(clamp, lt, rt, false, "start clamped");
            });
            test("fuzziness slider helpers", () =>
            {
                // 底部快捷栏与对比设置对话框共用 DescribeFuzziness，边界值需给出合理说明
                string d0 = CompareSettingsDialog.DescribeFuzziness(0);
                string d50 = CompareSettingsDialog.DescribeFuzziness(50);
                string d100 = CompareSettingsDialog.DescribeFuzziness(100);
                Assert(d0.Contains("当前：0") && d0.Contains("较严格"), "desc0=" + d0);
                Assert(d50.Contains("当前：50") && d50.Contains("默认"), "desc50=" + d50);
                Assert(d100.Contains("当前：100") && d100.Contains("最宽松"), "desc100=" + d100);
                Assert(CompareSettingsDialog.DescribeFuzziness(-5).Contains("当前：0"), "desc clamp low");
                Assert(CompareSettingsDialog.DescribeFuzziness(999).Contains("当前：100"), "desc clamp high");
                // 模糊度越高，配对阈值与等长块阈值都应单调放宽（阈值不升）；反馈值在 [0,1] 内
                double prevPair = 1.0, prevBlock = 1.0;
                for (int v = 0; v <= 100; v += 5)
                {
                    double pt = DiffEngine.PairThresholdFor(v);
                    double bt = DiffEngine.EqualBlockThresholdFor(v);
                    Assert(pt <= prevPair + 1e-9 && bt <= prevBlock + 1e-9 && pt >= 0 && pt <= 1 && bt >= 0 && bt <= 1,
                        "threshold monotonic at " + v + " pair=" + pt + " block=" + bt);
                    prevPair = pt; prevBlock = bt;
                }
                Assert(DiffEngine.PairThresholdFor(0) > DiffEngine.PairThresholdFor(50) && DiffEngine.PairThresholdFor(50) > DiffEngine.PairThresholdFor(100), "pair thresholds decrease with fuzziness");
                Assert(DiffEngine.EqualBlockThresholdFor(50) == 0 && DiffEngine.EqualBlockThresholdFor(100) == 0, "equal-block threshold zero at >=50");
                // 选择不同起始行与模糊度的组合仍满足差异结构不变量
                string l = "前言一\n前言二\n甲\n共同行\n乙丙\n结尾旧";
                string r = "前言改\n甲\n共同行\n乙丁\n结尾新";
                var d = DiffEngine.Compute(l, r, false, 80, 2, 1);
                Assert(d.StartLeftLine == 2 && d.StartRightLine == 1 && d.LeftMarks[0] == null && d.LeftMarks[1] == null && d.RightMarks[0] == null, "prefix ignored");
                Validate(d, l, r, false, "start+fuzz");
            });

            sb.Insert(0, "passed=" + passed + " failed=" + failed + Environment.NewLine);
            try { File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false)); } catch { }
            return failed == 0 ? 0 : 1;
        }

        private static string Mutate(string s, Random rnd)
        {
            int op = rnd.Next(5);
            if (op == 0) return s;
            if (op == 1 && s.Length > 0) return s + "改";
            if (op == 2) return s + " ";
            if (op == 3 && s.Length > 1) return s.Substring(0, s.Length / 2);
            return s + (char)('A' + rnd.Next(4));
        }

        private static string DumpFrags(DiffFragment[] f)
        {
            if (f == null) return "null";
            return string.Join(",", f.Select(x => x.Start + "+" + x.Length));
        }

        private static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void Validate(DiffResult d, string lt, string rt, bool iws, string tag)
        {
            string[] la = lt.Split('\n'), rb = rt.Split('\n');
            Assert(d.LeftMarks.Length == la.Length, tag + " left marks len");
            Assert(d.RightMarks.Length == rb.Length, tag + " right marks len");
            int curA = 0, curB = 0, hunkCount = 0, lo = 0, ro = 0, mod = 0;
            for (int bi = 0; bi < d.AlignBlocks.Count; bi++)
            {
                var b = d.AlignBlocks[bi];
                Assert(b.LeftStart == curA && b.RightStart == curB, tag + " align block not contiguous at " + bi);
                Assert(b.LeftCount >= 0 && b.RightCount >= 0, tag + " negative count");
                curA += b.LeftCount; curB += b.RightCount;
                if (b.IsIgnoredPrefix)
                {
                    for (int k = 0; k < b.LeftCount; k++) Assert(d.LeftMarks[b.LeftStart + k] == null, tag + " ignored prefix left marked");
                    for (int k = 0; k < b.RightCount; k++) Assert(d.RightMarks[b.RightStart + k] == null, tag + " ignored prefix right marked");
                    continue;
                }
                if (b.Equal)
                {
                    Assert(b.LeftCount == b.RightCount, tag + " equal block counts differ");
                    for (int k = 0; k < b.LeftCount; k++)
                    {
                        string x = la[b.LeftStart + k], y = rb[b.RightStart + k];
                        if (iws) { x = x.Trim(); y = y.Trim(); }
                        Assert(x == y, tag + " equal block lines differ");
                        Assert(d.LeftMarks[b.LeftStart + k] == null, tag + " equal line has left mark");
                        Assert(d.RightMarks[b.RightStart + k] == null, tag + " equal line has right mark");
                    }
                }
                else
                {
                    Assert(bi < 0 || true, "");
                    if (hunkCount >= d.Hunks.Count) throw new Exception(tag + " missing hunk");
                    var h = d.Hunks[hunkCount];
                    Assert(h.LeftStart == b.LeftStart && h.LeftCount == b.LeftCount && h.RightStart == b.RightStart && h.RightCount == b.RightCount,
                        tag + " hunk/align mismatch");
                    Assert(h.Index == hunkCount, tag + " hunk index");
                    Assert(h.LeftOnlyCount + h.ModifiedCount == b.LeftCount, tag + " hunk left count mismatch");
                    Assert(h.RightOnlyCount + h.ModifiedCount == b.RightCount, tag + " hunk right count mismatch");
                    int hl = 0, hr = 0, hm = 0;
                    for (int k = 0; k < b.LeftCount; k++)
                    {
                        int idx = b.LeftStart + k;
                        var mk = d.LeftMarks[idx];
                        Assert(mk != null, tag + " missing left mark in diff block");
                        if (mk == null) continue;
                        Assert(mk.Hunk == hunkCount, tag + " wrong hunk idx left");
                        if (mk.Kind == LineDiffKind.OnlyLeft) hl++;
                        else if (mk.Kind == LineDiffKind.Modified)
                        {
                            hm++;
                            Assert(la[idx].Length > 0, tag + " empty line marked modified");
                            if (mk.Fragments != null) ValidateFrags(mk.Fragments, la[idx].Length, tag + " left frags");
                        }
                        else Assert(false, tag + " unexpected left kind " + mk.Kind);
                    }
                    for (int k = 0; k < b.RightCount; k++)
                    {
                        int idx = b.RightStart + k;
                        var mk = d.RightMarks[idx];
                        Assert(mk != null, tag + " missing right mark in diff block");
                        if (mk == null) continue;
                        Assert(mk.Hunk == hunkCount, tag + " wrong hunk idx right");
                        if (mk.Kind == LineDiffKind.OnlyRight) hr++;
                        else if (mk.Kind == LineDiffKind.Modified)
                        {
                            Assert(rb[idx].Length > 0, tag + " empty right line marked modified");
                            if (mk.Fragments != null) ValidateFrags(mk.Fragments, rb[idx].Length, tag + " right frags");
                        }
                        else Assert(false, tag + " unexpected right kind " + mk.Kind);
                    }
                    Assert(hl == h.LeftOnlyCount && hr == h.RightOnlyCount && hm == h.ModifiedCount, tag + " hunk counts vs marks");
                    lo += hl; ro += hr; mod += hm;
                    hunkCount++;
                }
            }
            int acceptA = lt.Length == 0 ? 0 : la.Length;
            int acceptB = rt.Length == 0 ? 0 : rb.Length;
            if (curA != acceptA || curB != acceptB)
            {
                var dbg = new StringBuilder();
                dbg.Append(tag + " blocks do not cover all lines: curA=" + curA + "/" + la.Length + " curB=" + curB + "/" + rb.Length + " blocks=[");
                foreach (var b in d.AlignBlocks) dbg.Append((b.Equal ? "E" : "R") + b.LeftStart + "+" + b.LeftCount + "/" + b.RightStart + "+" + b.RightCount + " ");
                dbg.Append("]");
                throw new Exception(dbg.ToString());
            }
            Assert(hunkCount == d.Hunks.Count, tag + " extra hunks");
            Assert(lo == d.LeftOnlyLines && ro == d.RightOnlyLines && mod == d.ModifiedLines, tag + " total counts");
            Assert(d.Identical == (d.Hunks.Count == 0), tag + " identical flag");
            for (int i = 0; i < la.Length; i++) Assert(d.MapLeftToRight(i, true) >= 0 && d.MapLeftToRight(i, true) < rb.Length, tag + " map l2r out of range");
            for (int j = 0; j < rb.Length; j++) Assert(d.MapRightToLeft(j, true) >= 0 && d.MapRightToLeft(j, true) < la.Length, tag + " map r2l out of range");
        }

        private static void ValidateFrags(DiffFragment[] f, int lineLen, string tag)
        {
            int prevEnd = -1;
            foreach (var x in f)
            {
                Assert(x.Start >= 0 && x.Length > 0 && x.Start + x.Length <= lineLen, tag + " frag out of bounds");
                Assert(x.Start > prevEnd, tag + " frags overlap/unsorted");
                prevEnd = x.Start + x.Length - 1;
            }
        }
    }
}
