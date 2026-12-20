using System;
using System.Runtime.InteropServices;

namespace Nootepad
{
    internal static class Native
    {
        public const int WM_SETREDRAW = 0x000B;
        public const int WM_SETTEXT = 0x000C;
        public const int WM_SETFONT = 0x0030;
        public const int WM_VSCROLL = 0x0115;
        public const int WM_HSCROLL = 0x0114;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int EM_GETFIRSTVISIBLELINE = 0x00CE;
        public const int EM_GETLINECOUNT = 0x00BA;
        public const int EM_LINESCROLL = 0x00B6;
        public const int EM_LINEINDEX = 0x00BB;
        public const int EM_POSFROMCHAR = 0x00D6;
        public const int EM_EXLINEFROMCHAR = 0x0436;
        public const int EM_SCROLLCARET = 0x00B7;
        public const int EM_SETMARGINS = 0x00D3;
        public const int EM_SETOPTIONS = 0x044D;
        public const int EM_GETOPTIONS = 0x044E;
        public const int EM_EXSETSEL = 0x0437;
        public const int EM_SETCHARFORMAT = 0x0444;
        public const int SCF_SELECTION = 0x0001;
        public const uint CFM_BACKCOLOR = 0x04000000;
        public const int EC_LEFTMARGIN = 0x0001;
        public const int EC_RIGHTMARGIN = 0x0002;
        public const int ECOOP_AND = 0x0003;
        public const int ECO_AUTOWORDSELECTION = 0x0001;
        public const int SB_VERT = 1;
        public const int SB_HORZ = 0;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetWindowText(IntPtr hWnd, string text);

        /// <summary>关闭 RichEdit 的“自动按词选择”标志。
        /// 该标志会让超长中文文本的 WM_SETTEXT 慢几十倍（5MB 文件从约 0.3 秒变成 9 秒以上），
        /// 本编辑器的 AutoWordSelection 本来就关闭，所以清掉该位不影响使用。</summary>
        public static void DisableAutoWordSelection(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try { SendMessage(handle, EM_SETOPTIONS, (IntPtr)ECOOP_AND, (IntPtr)(~ECO_AUTOWORDSELECTION)); } catch { }
        }

        /// <summary>直接写入文本（绕过 WinForms 慢路径），要求已关闭自动按词选择。</summary>
        public static void SetTextFast(IntPtr handle, string text)
        {
            if (handle == IntPtr.Zero) return;
            DisableAutoWordSelection(handle);
            SetWindowText(handle, text ?? "");
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref Win32Rect lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref Point32 lParam);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr GetFocus();

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint dwFlags, int dx, int dy, int dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder sb, int maxCount);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hwnd, string subApp, string subIdList);

        [StructLayout(LayoutKind.Sequential)]
        public struct Win32Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct Point32 { public int X, Y; }

        public static int GetFirstVisibleLine(IntPtr handle)
        {
            return (int)SendMessage(handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
        }

        public static int GetLineCount(IntPtr handle)
        {
            return Math.Max(1, (int)SendMessage(handle, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero));
        }

        public static void ScrollLines(IntPtr handle, int horizontal, int vertical)
        {
            SendMessage(handle, EM_LINESCROLL, (IntPtr)horizontal, (IntPtr)vertical);
        }

        public static int GetLineIndex(IntPtr handle, int line)
        {
            return (int)SendMessage(handle, EM_LINEINDEX, (IntPtr)line, IntPtr.Zero);
        }

        public static int GetPhysicalLineFromChar(IntPtr handle, int charIndex)
        {
            return (int)SendMessage(handle, EM_EXLINEFROMCHAR, IntPtr.Zero, (IntPtr)charIndex);
        }

        public static void SetMargins(IntPtr handle, int left, int right)
        {
            int l = Math.Max(0, Math.Min(0xFFFF, left));
            int r = Math.Max(0, Math.Min(0xFFFF, right));
            SendMessage(handle, EM_SETMARGINS, (IntPtr)(EC_LEFTMARGIN | EC_RIGHTMARGIN), (IntPtr)((r << 16) | l));
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CHARRANGE { public int cpMin, cpMax; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct CHARFORMAT2
        {
            public int cbSize;
            public uint dwMask;
            public uint dwEffects;
            public int yHeight;
            public int yOffset;
            public int crTextColor;
            public byte bCharSet;
            public byte bPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public char[] szFaceName;
            public ushort wWeight;
            public short sSpacing;
            public int crBackColor;
            public int lcid;
            public uint dwReserved;
            public short sStyle;
            public ushort wKerning;
            public byte bUnderlineType;
            public byte bAnimation;
            public byte bRevAuthor;
            public byte bRevAuthorOrColor;
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessageRange(IntPtr hWnd, int msg, IntPtr wParam, ref CHARRANGE lParam);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessageCharFormat(IntPtr hWnd, int msg, IntPtr wParam, ref CHARFORMAT2 lParam);

        /// <summary>原生选定字符区间（不做滚动、不触发 WinForms 事件），比 rtb.Select 更轻。</summary>
        public static void SetSelectionRange(IntPtr handle, int start, int end)
        {
            if (handle == IntPtr.Zero) return;
            if (start < 0) start = 0;
            if (end < start) end = start;
            var cr = new CHARRANGE { cpMin = start, cpMax = end };
            SendMessageRange(handle, EM_EXSETSEL, IntPtr.Zero, ref cr);
        }

        /// <summary>原生给字符区间设置背景色（EM_EXSETSEL + EM_SETCHARFORMAT SCF_SELECTION）。</summary>
        public static void SetRangeBackColor(IntPtr handle, int start, int length, System.Drawing.Color color)
        {
            if (handle == IntPtr.Zero || length <= 0) return;
            SetSelectionRange(handle, start, start + length);
            var cf = new CHARFORMAT2
            {
                cbSize = Marshal.SizeOf(typeof(CHARFORMAT2)),
                dwMask = CFM_BACKCOLOR,
                crBackColor = (color.R & 0xFF) | ((color.G & 0xFF) << 8) | ((color.B & 0xFF) << 16)
            };
            SendMessageCharFormat(handle, EM_SETCHARFORMAT, (IntPtr)SCF_SELECTION, ref cf);
        }
    }
}
