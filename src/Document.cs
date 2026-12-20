using System;
using System.IO;

namespace Nootepad
{
    /// <summary>单个编辑窗格所编辑的文档元数据。</summary>
    public sealed class TextDocument
    {
        public string FilePath;
        public string UntitledName;
        public TextEncodingInfo Encoding;
        public string Newline;
        public bool IsModified;

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrEmpty(FilePath)) return Path.GetFileName(FilePath);
                return string.IsNullOrEmpty(UntitledName) ? "未命名" : UntitledName;
            }
        }

        public string TitlePath
        {
            get { return !string.IsNullOrEmpty(FilePath) ? FilePath : DisplayName; }
        }

        public string Directory
        {
            get
            {
                try { return !string.IsNullOrEmpty(FilePath) ? Path.GetDirectoryName(FilePath) : ""; }
                catch { return ""; }
            }
        }

        public static TextDocument NewUntitled(string name)
        {
            return new TextDocument
            {
                FilePath = null,
                UntitledName = name,
                Encoding = TextEncodingInfo.Utf8,
                Newline = "\r\n",
                IsModified = false
            };
        }

        public static TextDocument FromFile(string path, TextEncodingInfo enc, string newline, bool modified)
        {
            return new TextDocument
            {
                FilePath = path,
                UntitledName = null,
                Encoding = enc,
                Newline = newline,
                IsModified = modified
            };
        }
    }

    public struct SearchMatch
    {
        public int Start;
        public int Length;
        public SearchMatch(int start, int length) { Start = start; Length = length; }
    }

    public enum HunkNavigateDirection { Next = 1, Previous = -1 }
}
