using System;
using System.Collections.Generic;
using System.Text;

namespace Nootepad
{
    public enum LineDiffKind
    {
        None = 0,
        OnlyLeft = 1,   // 仅左侧有（绿色）
        OnlyRight = 2,  // 仅右侧有（粉色）
        Modified = 3    // 两侧都有但内容不同（黄色）
    }

    public struct DiffFragment
    {
        public int Start;
        public int Length;
        public DiffFragment(int start, int length) { Start = start; Length = length; }
    }

    public sealed class LineMark
    {
        public LineDiffKind Kind;
        public DiffFragment[] Fragments;
        public int Hunk;
    }

    public sealed class DiffHunk
    {
        public int Index;
        public int LeftStart, LeftCount, RightStart, RightCount;
        public int LeftOnlyCount, RightOnlyCount, ModifiedCount;
        public LineDiffKind DominantKind;

        public string KindLabel
        {
            get
            {
                bool l = LeftOnlyCount > 0, r = RightOnlyCount > 0, m = ModifiedCount > 0;
                if (m && !l && !r) return "内容不同";
                if (l && !r && !m) return "仅左侧有";
                if (r && !l && !m) return "仅右侧有";
                if (l && r && !m) return "左侧独有 / 右侧独有";
                return "混合差异";
            }
        }
    }

    public sealed class AlignBlock
    {
        public int LeftStart, LeftCount, RightStart, RightCount;
        public bool Equal;
        /// <summary>对比起始点之前被忽略的前缀块（仅用于滚动/光标映射，不产生差异）。</summary>
        public bool IsIgnoredPrefix;
    }

    public sealed class DiffResult
    {
        public LineMark[] LeftMarks;
        public LineMark[] RightMarks;
        public readonly List<DiffHunk> Hunks = new List<DiffHunk>();
        public readonly List<AlignBlock> AlignBlocks = new List<AlignBlock>();
        public int LeftLineCount, RightLineCount;
        public int LeftOnlyLines, RightOnlyLines, ModifiedLines;
        public bool IgnoredWhitespace;
        /// <summary>对比起始行（0 基）：该行之前的内容不参与对比。</summary>
        public int StartLeftLine, StartRightLine;
        public int Fuzziness = 50;

        public bool Identical { get { return Hunks.Count == 0; } }

        public static DiffResult MakeEmpty(int leftLines, int rightLines)
        {
            var r = new DiffResult
            {
                LeftMarks = new LineMark[Math.Max(0, leftLines)],
                RightMarks = new LineMark[Math.Max(0, rightLines)],
                LeftLineCount = leftLines,
                RightLineCount = rightLines
            };
            r.AlignBlocks.Add(new AlignBlock { LeftStart = 0, LeftCount = leftLines, RightStart = 0, RightCount = rightLines, Equal = true });
            return r;
        }

        /// <summary>把左侧行号映射到右侧最接近的对应行。</summary>
        public int MapLeftToRight(int line, bool forScroll)
        {
            if (RightLineCount <= 0) return 0;
            if (LeftLineCount <= 0) return 0;
            if (line < 0) line = 0;
            if (line >= LeftLineCount) line = LeftLineCount - 1;
            AlignBlock chosen = null;
            foreach (var b in AlignBlocks)
            {
                if (b.LeftCount <= 0)
                {
                    // 右侧插入块：位于 LeftStart 处。若正好在这个位置，滚动映射应跳到插入块之后。
                    if (b.LeftStart > line) break;
                    continue;
                }
                if (line >= b.LeftStart && line < b.LeftStart + b.LeftCount) { chosen = b; break; }
            }
            if (chosen == null)
            {
                for (int i = AlignBlocks.Count - 1; i >= 0; i--)
                {
                    if (AlignBlocks[i].LeftCount > 0) { chosen = AlignBlocks[i]; break; }
                }
            }
            if (chosen == null) return Math.Min(line, RightLineCount - 1);
            if (chosen.Equal) return Math.Min(RightLineCount - 1, chosen.RightStart + (line - chosen.LeftStart));
            if (chosen.RightCount <= 0) return Math.Max(0, Math.Min(RightLineCount - 1, chosen.RightStart));
            if (chosen.LeftCount == chosen.RightCount) return Math.Min(RightLineCount - 1, chosen.RightStart + (line - chosen.LeftStart));
            double t = (line - chosen.LeftStart + 0.0) / Math.Max(1, chosen.LeftCount - 1);
            int mapped = chosen.RightStart + (int)Math.Round(t * (chosen.RightCount - 1));
            return Math.Max(0, Math.Min(RightLineCount - 1, mapped));
        }

        public int MapRightToLeft(int line, bool forScroll)
        {
            if (LeftLineCount <= 0) return 0;
            if (RightLineCount <= 0) return 0;
            if (line < 0) line = 0;
            if (line >= RightLineCount) line = RightLineCount - 1;
            AlignBlock chosen = null;
            foreach (var b in AlignBlocks)
            {
                if (b.RightCount <= 0)
                {
                    if (b.RightStart > line) break;
                    continue;
                }
                if (line >= b.RightStart && line < b.RightStart + b.RightCount) { chosen = b; break; }
            }
            if (chosen == null)
            {
                for (int i = AlignBlocks.Count - 1; i >= 0; i--)
                {
                    if (AlignBlocks[i].RightCount > 0) { chosen = AlignBlocks[i]; break; }
                }
            }
            if (chosen == null) return Math.Min(line, LeftLineCount - 1);
            if (chosen.Equal) return Math.Min(LeftLineCount - 1, chosen.LeftStart + (line - chosen.RightStart));
            if (chosen.LeftCount <= 0) return Math.Max(0, Math.Min(LeftLineCount - 1, chosen.LeftStart));
            if (chosen.LeftCount == chosen.RightCount) return Math.Min(LeftLineCount - 1, chosen.LeftStart + (line - chosen.RightStart));
            double t = (line - chosen.RightStart + 0.0) / Math.Max(1, chosen.RightCount - 1);
            int mapped = chosen.LeftStart + (int)Math.Round(t * (chosen.LeftCount - 1));
            return Math.Max(0, Math.Min(LeftLineCount - 1, mapped));
        }
    }

    /// <summary>
    /// 文本对比核心：行级 Patience 锚点 + Myers 差异，块内按相似度配对，再对配对行做字符级差异。
    /// 纯函数、线程安全，可在后台线程调用。
    /// </summary>
    public static class DiffEngine
    {
        private const int MyersGapMaxD = 450;
        private const int CharMyersMaxD = 600;
        private const int AlignDpCellLimit = 36000;

        /// <summary>
        /// 对比入口。
        /// fuzziness 为模糊度 0–100：越低配对越严格（匹配的文字越少），越高越宽松（越多行会被配成“修改”），默认 50。
        /// leftStartLine / rightStartLine 为 0 基起始行：起点之前的内容不参与对比，但仍保留在结果中且不标差异。
        /// </summary>
        public static DiffResult Compute(string leftText, string rightText, bool ignoreWhitespace, int fuzziness = 50, int leftStartLine = 0, int rightStartLine = 0)
        {
            leftText = leftText ?? "";
            rightText = rightText ?? "";
            if (fuzziness < 0) fuzziness = 0;
            else if (fuzziness > 100) fuzziness = 100;

            string[] fullA = leftText.Split('\n');
            string[] fullB = rightText.Split('\n');
            int L = leftStartLine < 0 ? 0 : Math.Min(leftStartLine, fullA.Length - 1);
            int R = rightStartLine < 0 ? 0 : Math.Min(rightStartLine, fullB.Length - 1);

            if (L == 0 && R == 0)
            {
                var r0 = ComputeCore(leftText, rightText, ignoreWhitespace, fuzziness);
                r0.StartLeftLine = 0;
                r0.StartRightLine = 0;
                r0.Fuzziness = fuzziness;
                return r0;
            }

            string subLeft = string.Join("\n", fullA, L, fullA.Length - L);
            string subRight = string.Join("\n", fullB, R, fullB.Length - R);
            var inner = ComputeCore(subLeft, subRight, ignoreWhitespace, fuzziness);
            int n = fullA.Length, m = fullB.Length;
            var res = new DiffResult
            {
                LeftMarks = new LineMark[n],
                RightMarks = new LineMark[m],
                LeftLineCount = n,
                RightLineCount = m,
                IgnoredWhitespace = ignoreWhitespace,
                StartLeftLine = L,
                StartRightLine = R,
                Fuzziness = fuzziness,
                LeftOnlyLines = inner.LeftOnlyLines,
                RightOnlyLines = inner.RightOnlyLines,
                ModifiedLines = inner.ModifiedLines
            };
            for (int i = 0; i < inner.LeftMarks.Length && i + L < n; i++) res.LeftMarks[i + L] = inner.LeftMarks[i];
            for (int j = 0; j < inner.RightMarks.Length && j + R < m; j++) res.RightMarks[j + R] = inner.RightMarks[j];
            foreach (var h in inner.Hunks)
            {
                res.Hunks.Add(new DiffHunk
                {
                    Index = h.Index,
                    LeftStart = h.LeftStart + L, LeftCount = h.LeftCount,
                    RightStart = h.RightStart + R, RightCount = h.RightCount,
                    LeftOnlyCount = h.LeftOnlyCount, RightOnlyCount = h.RightOnlyCount, ModifiedCount = h.ModifiedCount,
                    DominantKind = h.DominantKind
                });
            }
            if (L > 0 || R > 0)
                res.AlignBlocks.Add(new AlignBlock { LeftStart = 0, LeftCount = L, RightStart = 0, RightCount = R, Equal = false, IsIgnoredPrefix = true });
            foreach (var b in inner.AlignBlocks)
            {
                res.AlignBlocks.Add(new AlignBlock
                {
                    LeftStart = b.LeftStart + L, LeftCount = b.LeftCount,
                    RightStart = b.RightStart + R, RightCount = b.RightCount,
                    Equal = b.Equal
                });
            }
            return res;
        }

        /// <summary>模糊度换算成“配成修改行”的最低相似度：0 → 0.90，50 → 0.30，100 → 0。</summary>
        public static double PairThresholdFor(int fuzziness)
        {
            if (fuzziness < 0) fuzziness = 0;
            else if (fuzziness > 100) fuzziness = 100;
            double t = 0.90 - 1.2 * (fuzziness / 100.0);
            return t < 0 ? 0 : t;
        }

        /// <summary>等长块：默认（≥50）沿用逐行配对；低于 50 时只把足够相似的行配成“修改”。</summary>
        public static double EqualBlockThresholdFor(int fuzziness)
        {
            if (fuzziness >= 50) return 0;
            if (fuzziness < 0) fuzziness = 0;
            double t = 0.90 - 1.8 * (fuzziness / 100.0);
            return t < 0 ? 0 : t;
        }

        private static DiffResult ComputeCore(string leftText, string rightText, bool ignoreWhitespace, int fuzziness)
        {
            string[] a = leftText.Split('\n');
            string[] b = rightText.Split('\n');
            int n = a.Length, m = b.Length;
            double pairThreshold = PairThresholdFor(fuzziness);
            double equalThreshold = EqualBlockThresholdFor(fuzziness);

            var res = new DiffResult
            {
                LeftMarks = new LineMark[n],
                RightMarks = new LineMark[m],
                LeftLineCount = n,
                RightLineCount = m,
                IgnoredWhitespace = ignoreWhitespace,
                Fuzziness = fuzziness
            };

            // 一侧完全为空：直接把另一侧所有行标为独有
            if (leftText.Length == 0 && rightText.Length > 0)
            {
                for (int j = 0; j < m; j++) res.RightMarks[j] = new LineMark { Kind = LineDiffKind.OnlyRight, Hunk = 0 };
                res.RightOnlyLines = m;
                res.Hunks.Add(new DiffHunk
                {
                    Index = 0, LeftStart = 0, LeftCount = 0, RightStart = 0, RightCount = m,
                    RightOnlyCount = m, DominantKind = LineDiffKind.OnlyRight
                });
                res.AlignBlocks.Add(new AlignBlock { LeftStart = 0, LeftCount = 0, RightStart = 0, RightCount = m, Equal = false });
                return res;
            }
            if (rightText.Length == 0 && leftText.Length > 0)
            {
                for (int i = 0; i < n; i++) res.LeftMarks[i] = new LineMark { Kind = LineDiffKind.OnlyLeft, Hunk = 0 };
                res.LeftOnlyLines = n;
                res.Hunks.Add(new DiffHunk
                {
                    Index = 0, LeftStart = 0, LeftCount = n, RightStart = 0, RightCount = 0,
                    LeftOnlyCount = n, DominantKind = LineDiffKind.OnlyLeft
                });
                res.AlignBlocks.Add(new AlignBlock { LeftStart = 0, LeftCount = n, RightStart = 0, RightCount = 0, Equal = false });
                return res;
            }

            string[] ka = ignoreWhitespace ? TrimAll(a) : a;
            string[] kb = ignoreWhitespace ? TrimAll(b) : b;

            // 快速路径：逐行键完全一致
            if (n == m)
            {
                bool same = true;
                for (int i = 0; i < n; i++)
                {
                    if (!string.Equals(ka[i], kb[i], StringComparison.Ordinal)) { same = false; break; }
                }
                if (same)
                {
                    res.AlignBlocks.Add(new AlignBlock { LeftStart = 0, LeftCount = n, RightStart = 0, RightCount = m, Equal = true });
                    return res;
                }
            }

            List<long> matches = FindMatches(ka, kb);

            int prevA = 0, prevB = 0, idx = 0;
            while (idx < matches.Count)
            {
                int ai = Hi(matches[idx]), bi = Lo(matches[idx]);
                if (ai > prevA || bi > prevB) ProcessReplace(res, a, b, prevA, ai, prevB, bi, pairThreshold, equalThreshold);
                int sa = ai, sb = bi, ea = ai, eb = bi;
                while (idx < matches.Count && Hi(matches[idx]) == ea && Lo(matches[idx]) == eb)
                {
                    ea++; eb++; idx++;
                }
                res.AlignBlocks.Add(new AlignBlock { LeftStart = sa, LeftCount = ea - sa, RightStart = sb, RightCount = eb - sb, Equal = true });
                prevA = ea; prevB = eb;
            }
            if (prevA < n || prevB < m) ProcessReplace(res, a, b, prevA, n, prevB, m, pairThreshold, equalThreshold);
            return res;
        }

        private static string[] TrimAll(string[] lines)
        {
            var r = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++) r[i] = lines[i].Trim();
            return r;
        }

        private static long Pack(int i, int j) { return ((long)i << 32) | (uint)j; }
        private static int Hi(long p) { return (int)(p >> 32); }
        private static int Lo(long p) { return (int)(p & 0xffffffffL); }

        // ------------------------------------------------------------------
        // 行匹配：两端裁剪 + 唯一行锚点（Patience LIS）+ Myers
        // ------------------------------------------------------------------
        private static List<long> FindMatches(string[] A, string[] B)
        {
            int n = A.Length, m = B.Length;
            var matches = new List<long>();
            var stack = new Stack<int[]>();
            stack.Push(new[] { 0, n, 0, m });
            while (stack.Count > 0)
            {
                int[] r = stack.Pop();
                int a0 = r[0], a1 = r[1], b0 = r[2], b1 = r[3];

                while (a0 < a1 && b0 < b1 && Eq(A[a0], B[b0]))
                {
                    matches.Add(Pack(a0, b0)); a0++; b0++;
                }
                while (a1 > a0 && b1 > b0 && Eq(A[a1 - 1], B[b1 - 1]))
                {
                    a1--; b1--; matches.Add(Pack(a1, b1));
                }
                if (a0 >= a1 || b0 >= b1) continue;

                var anchors = UniqueAnchors(A, a0, a1, B, b0, b1);
                if (anchors.Count > 0)
                {
                    int pa = a0, pb = b0;
                    for (int k = 0; k < anchors.Count; k++)
                    {
                        int ai = Hi(anchors[k]), bi = Lo(anchors[k]);
                        if (ai > pa && bi > pb) stack.Push(new[] { pa, ai, pb, bi });
                        matches.Add(anchors[k]);
                        pa = ai + 1; pb = bi + 1;
                    }
                    if (pa < a1 && pb < b1) stack.Push(new[] { pa, a1, pb, b1 });
                }
                else
                {
                    int maxD = Math.Min(MyersGapMaxD, (a1 - a0) + (b1 - b0));
                    var inner = MyersOnLines(A, a0, a1, B, b0, b1, maxD);
                    if (inner != null) matches.AddRange(inner);
                }
            }
            matches.Sort();
            return matches;
        }

        private static bool Eq(string x, string y)
        {
            return string.Equals(x, y, StringComparison.Ordinal);
        }

        private static List<long> UniqueAnchors(string[] A, int a0, int a1, string[] B, int b0, int b1)
        {
            var result = new List<long>();
            var ca = new Dictionary<string, int>(Math.Max(8, a1 - a0), StringComparer.Ordinal);
            for (int i = a0; i < a1; i++)
            {
                int c; ca.TryGetValue(A[i], out c); ca[A[i]] = c + 1;
            }
            var cb = new Dictionary<string, int>(Math.Max(8, b1 - b0), StringComparer.Ordinal);
            var ib = new Dictionary<string, int>(Math.Max(8, b1 - b0), StringComparer.Ordinal);
            for (int j = b0; j < b1; j++)
            {
                string s = B[j];
                if (!ca.ContainsKey(s)) continue;
                int c; cb.TryGetValue(s, out c); cb[s] = c + 1; ib[s] = j;
            }
            // 按 A 中的顺序收集 A、B 均只出现一次的公共行
            var seqA = new List<int>();
            var seqB = new List<int>();
            for (int i = a0; i < a1; i++)
            {
                string s = A[i];
                if (ca[s] != 1) continue;
                int c;
                if (!cb.TryGetValue(s, out c) || c != 1) continue;
                seqA.Add(i); seqB.Add(ib[s]);
            }
            int k = seqA.Count;
            if (k == 0) return result;
            if (k == 1)
            {
                result.Add(Pack(seqA[0], seqB[0]));
                return result;
            }
            // 对 B 下标序列求最长严格递增子序列
            int[] tails = new int[k];
            int[] tailIdx = new int[k];
            int[] prev = new int[k];
            int len = 0;
            for (int i = 0; i < k; i++)
            {
                int v = seqB[i];
                int lo = 0, hi = len;
                while (lo < hi)
                {
                    int mid = (lo + hi) >> 1;
                    if (tails[mid] < v) lo = mid + 1; else hi = mid;
                }
                tails[lo] = v;
                tailIdx[lo] = i;
                prev[i] = lo > 0 ? tailIdx[lo - 1] : -1;
                if (lo == len) len++;
            }
            var picked = new int[len];
            int cur = tailIdx[len - 1];
            for (int i = len - 1; i >= 0; i--) { picked[i] = cur; cur = prev[cur]; }
            for (int i = 0; i < len; i++)
            {
                int pos = picked[i];
                result.Add(Pack(seqA[pos], seqB[pos]));
            }
            return result;
        }

        private static List<long> MyersOnLines(string[] A, int a0, int a1, string[] B, int b0, int b1, int maxD)
        {
            int N = a1 - a0, M = b1 - b0;
            if (N == 0 || M == 0) return new List<long>();
            int max = Math.Min(maxD, N + M);
            int off = max + 1;
            int size = 2 * max + 3;
            int[] v = new int[size];
            var trace = new List<int[]>();
            int foundD = -1;
            for (int d = 0; d <= max; d++)
            {
                trace.Add((int[])v.Clone());
                for (int k = -d; k <= d; k += 2)
                {
                    int x;
                    if (k == -d || (k != d && v[off + k - 1] < v[off + k + 1])) x = v[off + k + 1];
                    else x = v[off + k - 1] + 1;
                    int y = x - k;
                    while (x < N && y < M && Eq(A[a0 + x], B[b0 + y])) { x++; y++; }
                    v[off + k] = x;
                    if (x >= N && y >= M) { foundD = d; break; }
                }
                if (foundD >= 0) break;
            }
            if (foundD < 0) return null;
            var res = new List<long>();
            int cx = N, cy = M;
            for (int d = foundD; d >= 0; d--)
            {
                int[] vd = trace[d];
                int k = cx - cy;
                int prevK;
                if (k == -d || (k != d && vd[off + k - 1] < vd[off + k + 1])) prevK = k + 1;
                else prevK = k - 1;
                int prevX = vd[off + prevK];
                int prevY = prevX - prevK;
                while (cx > prevX && cy > prevY)
                {
                    cx--; cy--;
                    res.Add(Pack(a0 + cx, b0 + cy));
                }
                cx = prevX; cy = prevY;
            }
            return res;
        }

        private static List<long> MyersOnChars(string A, int a0, int a1, string B, int b0, int b1, int maxD)
        {
            int N = a1 - a0, M = b1 - b0;
            if (N == 0 || M == 0) return new List<long>();
            int max = Math.Min(maxD, N + M);
            int off = max + 1;
            int size = 2 * max + 3;
            int[] v = new int[size];
            var trace = new List<int[]>();
            int foundD = -1;
            for (int d = 0; d <= max; d++)
            {
                trace.Add((int[])v.Clone());
                for (int k = -d; k <= d; k += 2)
                {
                    int x;
                    if (k == -d || (k != d && v[off + k - 1] < v[off + k + 1])) x = v[off + k + 1];
                    else x = v[off + k - 1] + 1;
                    int y = x - k;
                    while (x < N && y < M && A[a0 + x] == B[b0 + y]) { x++; y++; }
                    v[off + k] = x;
                    if (x >= N && y >= M) { foundD = d; break; }
                }
                if (foundD >= 0) break;
            }
            if (foundD < 0) return null;
            var res = new List<long>();
            int cx = N, cy = M;
            for (int d = foundD; d >= 0; d--)
            {
                int[] vd = trace[d];
                int k = cx - cy;
                int prevK;
                if (k == -d || (k != d && vd[off + k - 1] < vd[off + k + 1])) prevK = k + 1;
                else prevK = k - 1;
                int prevX = vd[off + prevK];
                int prevY = prevX - prevK;
                while (cx > prevX && cy > prevY)
                {
                    cx--; cy--;
                    res.Add(Pack(a0 + cx, b0 + cy));
                }
                cx = prevX; cy = prevY;
            }
            return res;
        }

        // ------------------------------------------------------------------
        // 非匹配块处理
        // ------------------------------------------------------------------
        private static void ProcessReplace(DiffResult res, string[] a, string[] b, int as0, int ae, int bs0, int be, double pairThreshold, double equalThreshold)
        {
            int la = ae - as0, lb = be - bs0;
            int hunkIndex = res.Hunks.Count;
            int leftOnly = 0, rightOnly = 0, modified = 0;

            List<long> pairs = null;
            if (la > 0 && lb > 0)
            {
                if (la == lb)
                {
                    // 等长块：模糊度 ≥ 50 时沿用逐行配对；低于 50 时只有足够相似的行才配成“修改”
                    pairs = new List<long>(la);
                    for (int i = 0; i < la; i++)
                    {
                        if (equalThreshold <= 0 || CouldPair(a[as0 + i], b[bs0 + i], equalThreshold))
                            pairs.Add(Pack(as0 + i, bs0 + i));
                    }
                }
                else if (la * lb <= AlignDpCellLimit)
                {
                    pairs = AlignBySimilarity(a, as0, la, b, bs0, lb, pairThreshold);
                }
                else if (Math.Max(la, lb) <= 3 * Math.Min(la, lb))
                {
                    int cnt = Math.Min(la, lb);
                    pairs = new List<long>(cnt);
                    for (int i = 0; i < cnt; i++)
                    {
                        if (pairThreshold <= 0 || CouldPair(a[as0 + i], b[bs0 + i], pairThreshold))
                            pairs.Add(Pack(as0 + i, bs0 + i));
                    }
                }
            }

            bool[] leftPaired = new bool[la];
            bool[] rightPaired = new bool[lb];
            if (pairs != null)
            {
                foreach (long p in pairs)
                {
                    int ai = Hi(p), bi = Lo(p);
                    leftPaired[ai - as0] = true;
                    rightPaired[bi - bs0] = true;
                    string x = a[ai], y = b[bi];
                    if (x.Length == 0 || y.Length == 0)
                    {
                        // 空行与有内容的行不构成“修改”，按各自独有处理更直观
                        leftPaired[ai - as0] = false;
                        rightPaired[bi - bs0] = false;
                        continue;
                    }
                    DiffFragment[] fa, fb;
                    DiffLineChars(x, y, out fa, out fb);
                    res.LeftMarks[ai] = new LineMark { Kind = LineDiffKind.Modified, Fragments = fa, Hunk = hunkIndex };
                    res.RightMarks[bi] = new LineMark { Kind = LineDiffKind.Modified, Fragments = fb, Hunk = hunkIndex };
                    modified++;
                }
            }

            for (int i = 0; i < la; i++)
            {
                if (leftPaired[i]) continue;
                res.LeftMarks[as0 + i] = new LineMark { Kind = LineDiffKind.OnlyLeft, Hunk = hunkIndex };
                leftOnly++;
            }
            for (int j = 0; j < lb; j++)
            {
                if (rightPaired[j]) continue;
                res.RightMarks[bs0 + j] = new LineMark { Kind = LineDiffKind.OnlyRight, Hunk = hunkIndex };
                rightOnly++;
            }

            var hunk = new DiffHunk
            {
                Index = hunkIndex,
                LeftStart = as0, LeftCount = la, RightStart = bs0, RightCount = lb,
                LeftOnlyCount = leftOnly, RightOnlyCount = rightOnly, ModifiedCount = modified
            };
            if (modified >= leftOnly && modified >= rightOnly && modified > 0) hunk.DominantKind = LineDiffKind.Modified;
            else if (leftOnly >= rightOnly && leftOnly > 0) hunk.DominantKind = LineDiffKind.OnlyLeft;
            else if (rightOnly > 0) hunk.DominantKind = LineDiffKind.OnlyRight;
            else hunk.DominantKind = LineDiffKind.Modified;
            res.Hunks.Add(hunk);
            res.AlignBlocks.Add(new AlignBlock { LeftStart = as0, LeftCount = la, RightStart = bs0, RightCount = lb, Equal = false });
            res.LeftOnlyLines += leftOnly;
            res.RightOnlyLines += rightOnly;
            res.ModifiedLines += modified;
        }

        /// <summary>两行能否配为“修改”：空行不参与配对；模糊度极高（阈值 ≤ 0）时任意非空行都可配对。</summary>
        private static bool CouldPair(string x, string y, double threshold)
        {
            if (x.Length == 0 || y.Length == 0) return true; // 之后会按“空行不配对”撤销
            if (threshold <= 0) return true;
            return QuickSimilarity(x, y) >= threshold - 1e-9;
        }

        private static List<long> AlignBySimilarity(string[] a, int a0, int la, string[] b, int b0, int lb, double threshold)
        {
            bool looseBonus = threshold <= 0;
            double pairFloor = Math.Max(0, threshold);
            double[] prev = new double[lb + 1];
            double[] cur = new double[lb + 1];
            byte[,] choice = new byte[la + 1, lb + 1];
            for (int i = 1; i <= la; i++)
            {
                cur[0] = 0;
                string x = a[a0 + i - 1];
                for (int j = 1; j <= lb; j++)
                {
                    double best = prev[j];
                    byte ch = 1; // 跳过左侧行
                    if (cur[j - 1] > best + 1e-12) { best = cur[j - 1]; ch = 2; }
                    double sim = QuickSimilarity(x, b[b0 + j - 1]);
                    if (sim >= pairFloor - 1e-9)
                    {
                        // 阈值 ≤ 0 时给配对加一个极小奖励，保证 0 相似度的行也能被优先配对
                        double cand = prev[j - 1] + sim + (looseBonus ? 1e-6 : 0);
                        if (cand > best + 1e-9)
                        {
                            best = cand; ch = 3;
                        }
                    }
                    cur[j] = best;
                    choice[i, j] = ch;
                }
                var t = prev; prev = cur; cur = t;
            }
            var pairs = new List<long>();
            int ii = la, jj = lb;
            while (ii > 0 && jj > 0)
            {
                byte ch = choice[ii, jj];
                if (ch == 3) { pairs.Add(Pack(a0 + ii - 1, b0 + jj - 1)); ii--; jj--; }
                else if (ch == 1) ii--;
                else jj--;
            }
            pairs.Reverse();
            return pairs;
        }

        /// <summary>行相似度（字符二元组 Dice 系数），用于不等长块内配对。</summary>
        private static double QuickSimilarity(string x, string y)
        {
            int nx = x.Length, ny = y.Length;
            if (nx == 0 || ny == 0) return 0;
            if (nx == 1 && ny == 1) return x[0] == y[0] ? 1.0 : 0.0;
            if (nx == 1) return y.IndexOf(x[0]) >= 0 ? 0.4 : 0.0;
            if (ny == 1) return x.IndexOf(y[0]) >= 0 ? 0.4 : 0.0;
            var counts = new Dictionary<int, int>(Math.Min(nx, 64));
            for (int i = 0; i + 1 < nx; i++)
            {
                int k = (x[i] << 16) | x[i + 1];
                int c; counts.TryGetValue(k, out c); counts[k] = c + 1;
            }
            int matched = 0;
            for (int i = 0; i + 1 < ny; i++)
            {
                int k = (y[i] << 16) | y[i + 1];
                int c;
                if (counts.TryGetValue(k, out c) && c > 0)
                {
                    counts[k] = c - 1; matched++;
                }
            }
            return 2.0 * matched / ((nx - 1) + (ny - 1));
        }

        // ------------------------------------------------------------------
        // 字符级差异（用于“修改”行内的片段高亮）
        // ------------------------------------------------------------------
        private static void DiffLineChars(string x, string y, out DiffFragment[] fa, out DiffFragment[] fb)
        {
            int nx = x.Length, ny = y.Length;
            int p = 0, maxP = Math.Min(nx, ny);
            while (p < maxP && x[p] == y[p]) p++;
            int s = 0, maxS = Math.Min(nx - p, ny - p);
            while (s < maxS && x[nx - 1 - s] == y[ny - 1 - s]) s++;
            int ax0 = p, ax1 = nx - s, by0 = p, by1 = ny - s;
            var la = new List<DiffFragment>();
            var lb = new List<DiffFragment>();

            if (ax0 < ax1 || by0 < by1)
            {
                int clenA = ax1 - ax0, clenB = by1 - by0;
                List<long> matches = null;
                if (clenA > 0 && clenB > 0)
                {
                    matches = MyersOnChars(x, ax0, ax1, y, by0, by1, Math.Min(CharMyersMaxD, clenA + clenB));
                }
                if (matches == null)
                {
                    // 差异过大：整段中间部分标为不同
                    if (clenA > 0) la.Add(new DiffFragment(ax0, clenA));
                    if (clenB > 0) lb.Add(new DiffFragment(by0, clenB));
                }
                else
                {
                    int curA = ax0, curB = by0;
                    for (int i = 0; i < matches.Count; i++)
                    {
                        int ma = Hi(matches[i]), mb = Lo(matches[i]);
                        if (ma > curA) la.Add(new DiffFragment(curA, ma - curA));
                        if (mb > curB) lb.Add(new DiffFragment(curB, mb - curB));
                        curA = ma + 1; curB = mb + 1;
                    }
                    if (ax1 > curA) la.Add(new DiffFragment(curA, ax1 - curA));
                    if (by1 > curB) lb.Add(new DiffFragment(curB, by1 - curB));
                }
            }
            fa = MergeFragments(la);
            fb = MergeFragments(lb);
        }

        private static DiffFragment[] MergeFragments(List<DiffFragment> list)
        {
            if (list.Count == 0) return null;
            list.Sort((p, q) => p.Start.CompareTo(q.Start));
            var merged = new List<DiffFragment>(list.Count);
            foreach (var f in list)
            {
                if (merged.Count > 0)
                {
                    var last = merged[merged.Count - 1];
                    if (f.Start <= last.Start + last.Length)
                    {
                        int newEnd = Math.Max(last.Start + last.Length, f.Start + f.Length);
                        if (newEnd <= last.Start + last.Length) continue;
                        merged[merged.Count - 1] = new DiffFragment(last.Start, newEnd - last.Start);
                        continue;
                    }
                }
                merged.Add(f);
            }
            return merged.ToArray();
        }
    }
}
