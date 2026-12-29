using System.Runtime.InteropServices;

namespace GameChatTranslator;

internal static class NativeMethods
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_TRANSPARENT = 0x00000020;

    public const int WM_HOTKEY = 0x0312;
    public const int HOTKEY_SELECT_REGION = 1;
    public const int HOTKEY_TOGGLE_RUN = 2;
    public const int HOTKEY_TOGGLE_CLICKTHROUGH = 3;

    public const uint VK_F8 = 0x77;
    public const uint VK_F9 = 0x78;
    public const uint VK_F10 = 0x79;

    private const uint SRCCOPY = 0x00CC0020;
    private const uint BI_RGB = 0;
    private const uint DIB_RGB_COLORS = 0;

    [DllImport("user32.dll")]
    public static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    public static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    /// <summary>
    /// 获取主显示器物理像素分辨率（不受 Windows DPI 缩放影响，适配 1080p / 2K / 4K / 125% / 150%）
    /// </summary>
    public static (int Width, int Height) GetPrimaryScreenPixels()
    {
        int w = GetSystemMetrics(SM_CXSCREEN);
        int h = GetSystemMetrics(SM_CYSCREEN);
        if (w > 0 && h > 0)
            return (w, h);

        if (GetWindowRect(GetDesktopWindow(), out RECT r))
            return (r.Right - r.Left, r.Bottom - r.Top);

        return (1920, 1080);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(
        IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
        IntPtr hdcSrc, int nXSrc, int nYSrc, uint dwRop);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(
        IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines,
        byte[]? lpvBits, ref BITMAPINFO lpbi, uint uUsage);

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    public static void SetClickThrough(IntPtr hwnd, bool clickThrough)
    {
        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        if (clickThrough)
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT);
        else
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle & ~WS_EX_TRANSPARENT);
    }

    /// <summary>
    /// 使用 Win32 BitBlt 直接抓取指定区域为 BGRA32 字节数组（零 NuGet 依赖，超低开销）
    /// </summary>
    public static byte[]? CaptureRegionBgra(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return null;

        IntPtr desktopHwnd = GetDesktopWindow();
        IntPtr srcDc = GetWindowDC(desktopHwnd);
        if (srcDc == IntPtr.Zero)
            return null;

        IntPtr memDc = CreateCompatibleDC(srcDc);
        IntPtr hBitmap = CreateCompatibleBitmap(srcDc, width, height);
        IntPtr oldObj = SelectObject(memDc, hBitmap);

        try
        {
            if (!BitBlt(memDc, 0, 0, width, height, srcDc, x, y, SRCCOPY))
                return null;

            var bi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height, // top-down
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = BI_RGB
                }
            };

            byte[] buffer = new byte[width * height * 4];
            int scanLines = GetDIBits(memDc, hBitmap, 0, (uint)height, buffer, ref bi, DIB_RGB_COLORS);
            return scanLines > 0 ? buffer : null;
        }
        finally
        {
            SelectObject(memDc, oldObj);
            DeleteObject(hBitmap);
            DeleteDC(memDc);
            ReleaseDC(desktopHwnd, srcDc);
        }
    }

    /// <summary>
    /// 轻量级采样帧哈希：只有画面变化时才触发 OCR，大幅降低 CPU 占用
    /// </summary>
    public static ulong ComputeSampleHash(byte[] bgra, int step = 128)
    {
        ulong hash = 14695981039346656037UL; // FNV-1a offset basis
        for (int i = 0; i < bgra.Length; i += step)
        {
            hash ^= bgra[i];
            hash *= 1099511628211UL;
        }
        return hash;
    }
}
