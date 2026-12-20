using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nootepad
{
    /// <summary>DPI 与尺寸换算辅助（系统 DPI 感知）。</summary>
    public static class Ui
    {
        public static float Scale = 1f;

        public static void InitDpi()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero)) Scale = Math.Max(1f, g.DpiX / 96f);
            }
            catch { Scale = 1f; }
        }

        public static int Px(float v) { return (int)Math.Round(v * Scale); }

        public static float Pxf(float v) { return v * Scale; }

        public static readonly Color Transparent = Color.Transparent;
    }
}
