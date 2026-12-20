using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Nootepad
{
    /// <summary>应用配置，以“软件名_配置.txt”的形式保存在程序同目录。</summary>
    public sealed class AppConfig
    {
        public const string AppName = "Nootepad";
        public const string ConfigFileName = AppName + "_配置.txt";
        public const int MaxRecent = 10;
        /// <summary>旧版软件名对应的配置文件名：新版首次运行时自动沿用其内容。</summary>
        private static readonly string[] LegacyConfigFileNames = { "Nootepad--_配置.txt", "双窗小说校对器_配置.txt" };

        // 窗口
        public int WindowX = int.MinValue;
        public int WindowY = int.MinValue;
        public int WindowWidth = 1380;
        public int WindowHeight = 880;
        public bool Maximized;

        // 编辑器
        public string FontName = "Microsoft YaHei UI";
        public float FontSize = 11f;
        public bool WordWrap = true;
        public bool SyncScroll = true;
        public bool ShowOverview = true;
        public bool IgnoreWhitespace = false;
        public bool ShowLineNumbers = false;
        public string ThemeKey = "light";

        // 对比
        public int DiffFuzziness = 50;

        // 小说校对工具
        public string IndentText = NovelTools.DefaultIndent;
        public bool IndentSkipChapter = true;
        public string ChapterPattern = NovelTools.DefaultChapterPattern;
        public bool ChapterNumDigitStyle = false;

        // 文件
        public string LastOpenDir = "";
        public string LastSaveDir = "";
        public List<string> RecentFiles = new List<string>();

        public string ConfigPath
        {
            get { return Path.Combine(AppPaths.ExeDir, ConfigFileName); }
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# " + AppName + " 配置文件");
                sb.AppendLine("# 本文件保存在程序同目录，删除后会自动恢复默认设置。");
                sb.AppendLine("# 编码：UTF-8。可在程序内通过菜单修改设置，无需手动编辑。");
                sb.AppendLine();
                sb.AppendLine("[窗口]");
                if (WindowX != int.MinValue) sb.AppendLine("WindowX=" + WindowX.ToString(CultureInfo.InvariantCulture));
                if (WindowY != int.MinValue) sb.AppendLine("WindowY=" + WindowY.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WindowWidth=" + WindowWidth.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WindowHeight=" + WindowHeight.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WindowMaximized=" + B(Maximized));
                sb.AppendLine();
                sb.AppendLine("[编辑器]");
                sb.AppendLine("FontName=" + (FontName ?? "").Replace("\r", "").Replace("\n", ""));
                sb.AppendLine("FontSize=" + FontSize.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("WordWrap=" + B(WordWrap));
                sb.AppendLine("SyncScroll=" + B(SyncScroll));
                sb.AppendLine("ShowOverview=" + B(ShowOverview));
                sb.AppendLine("IgnoreWhitespace=" + B(IgnoreWhitespace));
                sb.AppendLine("ShowLineNumbers=" + B(ShowLineNumbers));
                sb.AppendLine("Theme=" + (ThemeKey ?? "light"));
                sb.AppendLine();
                sb.AppendLine("[对比]");
                sb.AppendLine("DiffFuzziness=" + Math.Max(0, Math.Min(100, DiffFuzziness)).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine();
                sb.AppendLine("[小说工具]");
                sb.AppendLine("IndentText=" + EscapeWs(string.IsNullOrEmpty(IndentText) ? NovelTools.DefaultIndent : IndentText));
                sb.AppendLine("IndentSkipChapter=" + B(IndentSkipChapter));
                sb.AppendLine("ChapterPattern=" + OneLine(string.IsNullOrWhiteSpace(ChapterPattern) ? NovelTools.DefaultChapterPattern : ChapterPattern));
                sb.AppendLine("ChapterNumStyle=" + (ChapterNumDigitStyle ? "digits" : "standard"));
                sb.AppendLine();
                sb.AppendLine("[文件]");
                sb.AppendLine("LastOpenDir=" + OneLine(LastOpenDir));
                sb.AppendLine("LastSaveDir=" + OneLine(LastSaveDir));
                for (int i = 0; i < RecentFiles.Count && i < MaxRecent; i++)
                    sb.AppendLine("Recent" + i.ToString(CultureInfo.InvariantCulture) + "=" + OneLine(RecentFiles[i]));
                sb.AppendLine();

                string path = ConfigPath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                try
                {
                    File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                    if (File.Exists(path))
                    {
                        try { File.Replace(tmp, path, null); }
                        catch { File.Copy(tmp, path, true); File.Delete(tmp); }
                    }
                    else
                    {
                        File.Move(tmp, path);
                    }
                }
                catch
                {
                    // 极少数情况下临时文件方式受限，退回到直接写入
                    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
            catch
            {
                // 配置写入失败不应影响正常使用
            }
        }

        public static AppConfig Load()
        {
            var cfg = new AppConfig();
            if (!UiFonts.IsInstalled(cfg.FontName))
            {
                if (UiFonts.IsInstalled("Microsoft YaHei")) cfg.FontName = "Microsoft YaHei";
                else if (UiFonts.IsInstalled("SimSun")) cfg.FontName = "SimSun";
                else cfg.FontName = UiFonts.UiFamily;
            }
            string path = Path.Combine(AppPaths.ExeDir, ConfigFileName);
            try
            {
                if (!File.Exists(path))
                {
                    // 从旧版软件名（Nootepad-- / 双窗小说校对器）的配置自动迁移
                    foreach (string legacyName in LegacyConfigFileNames)
                    {
                        string legacy = Path.Combine(AppPaths.ExeDir, legacyName);
                        if (!File.Exists(legacy)) continue;
                        try { File.Copy(legacy, path, false); }
                        catch { path = legacy; }
                        break;
                    }
                }
                if (!File.Exists(path)) return cfg;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("[")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "WindowX": int xi; if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out xi)) cfg.WindowX = xi; break;
                        case "WindowY": int yi; if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out yi)) cfg.WindowY = yi; break;
                        case "WindowWidth": int wi; if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out wi)) cfg.WindowWidth = Math.Max(900, Math.Min(8000, wi)); break;
                        case "WindowHeight": int hi; if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out hi)) cfg.WindowHeight = Math.Max(600, Math.Min(8000, hi)); break;
                        case "WindowMaximized": cfg.Maximized = ParseB(val); break;
                        case "FontName": if (!string.IsNullOrWhiteSpace(val)) cfg.FontName = val; break;
                        case "FontSize": float fs; if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out fs)) cfg.FontSize = Math.Max(6f, Math.Min(48f, fs)); break;
                        case "WordWrap": cfg.WordWrap = ParseB(val); break;
                        case "SyncScroll": cfg.SyncScroll = ParseB(val); break;
                        case "ShowOverview": cfg.ShowOverview = ParseB(val); break;
                        case "IgnoreWhitespace": cfg.IgnoreWhitespace = ParseB(val); break;
                        case "ShowLineNumbers": cfg.ShowLineNumbers = ParseB(val); break;
                        case "Theme": cfg.ThemeKey = (val == "eye" || val == "dark") ? val : "light"; break;
                        case "DiffFuzziness": int fz; if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out fz)) cfg.DiffFuzziness = Math.Max(0, Math.Min(100, fz)); break;
                        case "IndentText": { string it = UnescapeWs(val); if (!string.IsNullOrEmpty(it)) cfg.IndentText = it; break; }
                        case "IndentSkipChapter": cfg.IndentSkipChapter = ParseB(val); break;
                        case "ChapterPattern": if (!string.IsNullOrWhiteSpace(val)) cfg.ChapterPattern = val; break;
                        case "ChapterNumStyle": cfg.ChapterNumDigitStyle = string.Equals(val, "digits", StringComparison.OrdinalIgnoreCase); break;
                        case "LastOpenDir": cfg.LastOpenDir = val; break;
                        case "LastSaveDir": cfg.LastSaveDir = val; break;
                        default:
                            if (key.StartsWith("Recent", StringComparison.Ordinal))
                            {
                                int ri;
                                if (int.TryParse(key.Substring(6), out ri) && ri >= 0 && ri < MaxRecent && val.Length > 0)
                                {
                                    while (cfg.RecentFiles.Count <= ri) cfg.RecentFiles.Add("");
                                    cfg.RecentFiles[ri] = val;
                                }
                            }
                            break;
                    }
                }
                // 清理空项并去重
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var cleaned = new List<string>();
                foreach (var r in cfg.RecentFiles)
                {
                    if (string.IsNullOrWhiteSpace(r)) continue;
                    if (seen.Add(r)) cleaned.Add(r);
                }
                cfg.RecentFiles = cleaned;
                if (!UiFonts.IsInstalled(cfg.FontName))
                {
                    cfg.FontName = UiFonts.UiFamily;
                }
                // 校验小说工具设置，损坏时回落默认值
                if (string.IsNullOrEmpty(cfg.IndentText) || cfg.IndentText.IndexOf('\n') >= 0 || cfg.IndentText.IndexOf('\r') >= 0)
                    cfg.IndentText = NovelTools.DefaultIndent;
                if (string.IsNullOrWhiteSpace(cfg.ChapterPattern) || NovelTools.TryBuildRegex(cfg.ChapterPattern) == null)
                    cfg.ChapterPattern = NovelTools.DefaultChapterPattern;
            }
            catch
            {
                // 配置损坏时使用默认值
            }
            return cfg;
        }

        public void AddRecent(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try { path = Path.GetFullPath(path); } catch { }
            RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            RecentFiles.Insert(0, path);
            if (RecentFiles.Count > MaxRecent) RecentFiles.RemoveRange(MaxRecent, RecentFiles.Count - MaxRecent);
        }

        private static string B(bool v) { return v ? "1" : "0"; }

        private static bool ParseB(string v)
        {
            v = (v ?? "").Trim();
            return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "yes", StringComparison.OrdinalIgnoreCase);
        }

        private static string OneLine(string s)
        {
            return (s ?? "").Replace("\r", "").Replace("\n", "");
        }

        /// <summary>配置值转义：保留空白类缩进字符（空格、Tab、全角空格），避免被 INI 解析 Trim 掉。</summary>
        private static string EscapeWs(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
            {
                if (c == '\\') sb.Append("\\\\");
                else if (c == ' ') sb.Append("\\s");
                else if (c == '\t') sb.Append("\\t");
                else if (c == '\u3000') sb.Append("\\u3000");
                else if (c == '\r' || c == '\n') { }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string UnescapeWs(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    if (n == 's') sb.Append(' ');
                    else if (n == 't') sb.Append('\t');
                    else if (n == '\\') sb.Append('\\');
                    else if (n == 'u' && i + 4 < s.Length)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                        {
                            sb.Append((char)code);
                            i += 4;
                        }
                        else { sb.Append('\\'); sb.Append(n); }
                    }
                    else { sb.Append('\\'); sb.Append(n); }
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }

    public static class AppPaths
    {
        public static string ExeDir
        {
            get
            {
                try
                {
                    string loc = typeof(AppPaths).Assembly.Location;
                    if (!string.IsNullOrEmpty(loc)) return Path.GetDirectoryName(loc);
                }
                catch { }
                return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            }
        }
    }
}
