// Windows calls used by the hub. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace WaggleHub.Services {
    public static class Native {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);

        public static string ClassName(IntPtr h) { var sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
        public static string Title(IntPtr h) { var sb = new StringBuilder(1024); GetWindowText(h, sb, 1024); return sb.ToString(); }
        public static uint ProcessOf(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }

        /// <summary>All top-level windows (visible or hidden) with this class name.</summary>
        public static List<IntPtr> WindowsOfClass(string cls) {
            var list = new List<IntPtr>();
            EnumWindows((h, l) => { if (ClassName(h) == cls) list.Add(h); return true; }, IntPtr.Zero);
            return list;
        }

        /// <summary>All top-level windows whose class name starts with this text (WPF windows are "HwndWrapper[...]").</summary>
        public static List<IntPtr> WindowsOfClassPrefix(string prefix) {
            var list = new List<IntPtr>();
            EnumWindows((h, l) => { if (ClassName(h).StartsWith(prefix, StringComparison.Ordinal)) list.Add(h); return true; }, IntPtr.Zero);
            return list;
        }

        /// <summary>Client area in screen pixels: x, y, width, height (null if the window is gone).</summary>
        public static int[] ClientRect(IntPtr h) {
            RECT r; if (!GetClientRect(h, out r)) return null;
            var p = new POINT(); if (!ClientToScreen(h, ref p)) return null;
            return new[] { p.X, p.Y, r.R - r.L, r.B - r.T };
        }

        /// <summary>Process that owns the top-level window under a screen point.</summary>
        public static uint ProcessAtPoint(int x, int y) {
            var h = WindowFromPoint(new POINT { X = x, Y = y });
            if (h == IntPtr.Zero) return 0;
            var root = GetAncestor(h, 2);
            return ProcessOf(root == IntPtr.Zero ? h : root);
        }

        /// <summary>Picture of one window even when it is covered (PrintWindow with full DirectX content).</summary>
        public static Bitmap CaptureWindow(IntPtr hwnd) {
            RECT r; if (!GetClientRect(hwnd, out r)) return null;
            int w = r.R - r.L, h = r.B - r.T; if (w <= 0 || h <= 0) return null;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) {
                var hdc = g.GetHdc();
                bool ok = PrintWindow(hwnd, hdc, 3);
                g.ReleaseHdc(hdc);
                if (!ok) { bmp.Dispose(); return null; }
            }
            return bmp;
        }

        /// <summary>
        /// Same check as the engine's WaggleFindPollenBoxTop (lib\roblox\Roblox.ahk):
        /// the light "Pollen" box at the top centre of the game. Returns row + 1, or -1 if not found.
        /// Reads the pixels in one pass (LockBits) instead of GetPixel per pixel.
        /// </summary>
        public static int FindPollenOffset(Bitmap bmp) {
            int w = bmp.Width, h = bmp.Height;
            var cream = new int[h]; var dark = new int[h];
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try {
                var row = new byte[w * 4];
                for (int y = 0; y < h; y++) {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    for (int x = 0; x < w; x++) {
                        int b = row[x * 4], g = row[x * 4 + 1], r = row[x * 4 + 2];
                        int mn = Math.Min(r, Math.Min(g, b)), mx = Math.Max(r, Math.Max(g, b));
                        if (mn > 175 && mx - mn <= 40) cream[y]++;
                        else if (r + g + b < 150) dark[y]++;
                    }
                }
            } finally { bmp.UnlockBits(data); }
            double full = w * 0.8;
            for (int y = 0; y + 31 < h; y++) {
                if (cream[y] < full || (y > 0 && cream[y - 1] >= full)) continue;
                bool ok = true;
                for (int i = 1; i <= 10; i++) if (cream[y + i] < full) ok = false;
                if (!ok) continue;
                int text = 0;
                for (int i = 12; i <= 26; i++) if (dark[y + i] >= 4) text++;
                if (text >= 5 && cream[y + 30] >= full) return y + 1;
            }
            return -1;
        }

        // ---- for the game watchdog: a 32 x 18 grey thumbnail of a picture, and the mean difference of two (0 = identical, 255 = black vs white)
        public static byte[] Thumb(Bitmap bmp) {
            using (var t = new Bitmap(bmp, 32, 18)) {
                var a = new byte[32 * 18];
                for (int y = 0; y < 18; y++) for (int x = 0; x < 32; x++) { var c = t.GetPixel(x, y); a[y * 32 + x] = (byte)((c.R * 3 + c.G * 6 + c.B) / 10); }
                return a;
            }
        }
        public static double ThumbDiff(byte[] a, byte[] b) {
            if (a == null || b == null || a.Length != b.Length) return 255;
            long s = 0; for (int i = 0; i < a.Length; i++) s += Math.Abs(a[i] - b[i]);
            return (double)s / a.Length;
        }

        // ---- taking the focus back from the engine at start-up
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        public static uint ForegroundPid() { var h = GetForegroundWindow(); return h == IntPtr.Zero ? 0 : ProcessOf(h); }
        /// <summary>A plain SetForegroundWindow is refused while another process has the focus; sharing its input state for a moment is allowed.</summary>
        public static bool TakeFocusBack(IntPtr h) {
            var fg = GetForegroundWindow();
            uint fgThread = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out _), me = GetCurrentThreadId();
            bool att = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
            BringWindowToTop(h); SetForegroundWindow(h);
            if (att) AttachThreadInput(me, fgThread, false);
            return GetForegroundWindow() == h;
        }
    }
}
