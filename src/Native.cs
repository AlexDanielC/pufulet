using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class Native
{
    public const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 8, WS_EX_NOACTIVATE = 0x08000000;
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint Size, Time; }
    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFO { public int Size, Width, Height; public short Planes, Bits; public int Compression, SizeImage, XPels, YPels, Used, Important, Pad; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);

    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref Size size, IntPtr src, ref POINT sp, int key, ref BLEND b, int flags);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint usage, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT li);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int r, int n);

    public static double UserIdleSeconds()
    {
        LASTINPUT li = new LASTINPUT(); li.Size = 8;
        return GetLastInputInfo(ref li) ? unchecked((uint)Environment.TickCount - li.Time) / 1000.0 : 0;
    }
    public static bool Cloaked(IntPtr h) { int c; return DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0; }
    public static RECT Bounds(IntPtr h) { RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r); return r; }
    public static string Class(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
    public static bool IsShell(string c) { return c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "Windows.UI.Core.CoreWindow"; }
}

/// A premultiplied 32-bit picture whose pixels we can reach directly.
unsafe class Surface : IDisposable
{
    public readonly int W, H; public readonly Bitmap Bmp; public readonly Graphics G; public readonly uint* Px;
    IntPtr mem;
    public Surface(int w, int h) { W = w; H = h; mem = Marshal.AllocHGlobal(w * h * 4); Px = (uint*)mem; Clear(); Bmp = Wrap(w, h, mem); G = Gfx(Bmp); }
    public static Bitmap Wrap(int w, int h, IntPtr p) { return new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, p); }
    public static Graphics Gfx(Bitmap b)
    {
        var g = Graphics.FromImage(b);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        return g;
    }
    public void Clear() { for (int i = 0, n = W * H; i < n; i++) Px[i] = 0; }
    public void Dispose() { G.Dispose(); Bmp.Dispose(); Marshal.FreeHGlobal(mem); }
    /// dst = a*(1-t) + b*t, for every channel
    public static void Lerp(uint* dst, uint* a, uint* b, int n, float t)
    {
        uint k = (uint)(t * 256), j = 256 - k;
        for (int i = 0; i < n; i++)
        {
            uint p = a[i], q = b[i];
            if (p == q) { dst[i] = p; continue; }
            dst[i] = ((((p & 0xFF00FF) * j + (q & 0xFF00FF) * k) >> 8) & 0xFF00FF) | ((((p >> 8) & 0xFF00FF) * j + ((q >> 8) & 0xFF00FF) * k) & 0xFF00FF00);
        }
    }
}

/// Invisible-frame, always-on-top, never-focused window with per-pixel transparency.
/// Fully transparent pixels let clicks fall through to whatever is underneath.
unsafe class PetWindow : Form
{
    public int CW, CH; public Bitmap Canvas; public Graphics G; public uint* Px;
    IntPtr dc, dib, old; readonly bool clickThrough; bool shown;
    public PetWindow(int w, int h, bool clickThrough)
    {
        this.clickThrough = clickThrough; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None; Text = "Pufuleț"; Size = new Size(w, h); Alloc(w, h);
    }
    public void Alloc(int w, int h)
    {
        Free(); CW = w; CH = h;
        dc = Native.CreateCompatibleDC(IntPtr.Zero);
        var bi = new Native.BITMAPINFO(); bi.Size = 40; bi.Width = w; bi.Height = -h; bi.Planes = 1; bi.Bits = 32;
        IntPtr bits; dib = Native.CreateDIBSection(dc, ref bi, 0, out bits, IntPtr.Zero, 0); old = Native.SelectObject(dc, dib);
        Px = (uint*)bits; Canvas = Surface.Wrap(w, h, bits); G = Surface.Gfx(Canvas);
    }
    void Free()
    {
        if (dc == IntPtr.Zero) return;
        G.Dispose(); Canvas.Dispose(); Native.SelectObject(dc, old); Native.DeleteObject(dib); Native.DeleteDC(dc); dc = IntPtr.Zero;
    }
    protected override void Dispose(bool d) { Free(); base.Dispose(d); }
    public void ClearCanvas() { for (int i = 0, n = CW * CH; i < n; i++) Px[i] = 0; }
    protected override CreateParams CreateParams
    {
        get { var c = base.CreateParams; c.Style = unchecked((int)0x80000000); c.ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE | (clickThrough ? Native.WS_EX_TRANSPARENT : 0); return c; }
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }                 // WM_MOUSEACTIVATE -> MA_NOACTIVATE
        if (m.Msg == 0x02E0) return;                                        // WM_DPICHANGED: we size ourselves
        base.WndProc(ref m);
    }
    public void Present(int x, int y)
    {
        G.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        var p = new Native.POINT(x, y); var z = new Size(CW, CH); var s = new Native.POINT(0, 0);
        var b = new Native.BLEND(); b.Alpha = 255; b.Format = 1;
        Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref p, ref z, dc, ref s, 0, ref b, 2);
        if (!shown) { shown = true; Native.ShowWindow(Handle, 8); }           // SW_SHOWNA
    }
    public bool IsUp { get { return shown; } }
    public void HideNow() { if (shown) { shown = false; Native.ShowWindow(Handle, 0); } }
    public void OnTop() { if (shown) Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
}

/// The tops of open windows, as ledges a cat can stand on.
struct Ledge { public IntPtr Hwnd; public float L, R, Y; }

static class Ledges
{
    static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    public static List<Ledge> Scan(Rectangle wa, float S)
    {
        var res = new List<Ledge>(); var above = new List<Native.RECT>();
        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.GetWindowTextLength(h) == 0) return true;
            long ex = Native.GetWindowLongPtr(h, -20).ToInt64();
            if ((ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE)) != 0) return true;
            uint pid; Native.GetWindowThreadProcessId(h, out pid); if (pid == me || Native.Cloaked(h)) return true;
            if (Native.IsShell(Native.Class(h))) return true;
            var r = Native.Bounds(h); if (r.R - r.L < 60 || r.B - r.T < 40) return true;
            if (!Native.IsZoomed(h) && r.T > wa.Top + 150 * S && r.T < wa.Bottom - 80 * S)
            {
                var segs = new List<PointF>(); segs.Add(new PointF(Math.Max(r.L + 14 * S, wa.Left + 60 * S), Math.Min(r.R - 14 * S, wa.Right - 60 * S)));
                foreach (var o in above)
                {
                    if (o.T - 4 > r.T || o.B <= r.T) continue;
                    var next = new List<PointF>();
                    foreach (var s in segs)
                    {
                        if (o.R <= s.X || o.L >= s.Y) { next.Add(s); continue; }
                        if (o.L > s.X) next.Add(new PointF(s.X, o.L));
                        if (o.R < s.Y) next.Add(new PointF(o.R, s.Y));
                    }
                    segs = next;
                }
                foreach (var s in segs) if (s.Y - s.X > 130 * S) { var g = new Ledge(); g.Hwnd = h; g.L = s.X; g.R = s.Y; g.Y = r.T; res.Add(g); }
            }
            above.Add(r); return true;
        }, IntPtr.Zero);
        return res;
    }
    public static bool FullscreenOn(Rectangle screen)
    {
        IntPtr f = Native.GetForegroundWindow(); if (f == IntPtr.Zero || Native.IsShell(Native.Class(f))) return false;
        uint pid; Native.GetWindowThreadProcessId(f, out pid); if (pid == me) return false;
        if ((Native.GetWindowLongPtr(f, -16).ToInt64() & 0xC00000) == 0xC00000) return false;   // has a title bar
        var r = Native.Bounds(f); return r.L <= screen.Left && r.T <= screen.Top && r.R >= screen.Right && r.B >= screen.Bottom;
    }
}
