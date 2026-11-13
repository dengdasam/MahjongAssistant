using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Mahjong.Vision;

/// <summary>How a table window's pixels are obtained.</summary>
public enum WindowCaptureMode
{
    /// <summary>Read screen pixels (original behaviour); an occluded window cannot be read.</summary>
    Screen,

    /// <summary>Prefer PrintWindow, fall back to screen pixels if it renders blank.</summary>
    Print,

    /// <summary>Alias of Print: automatic fallback is always on to avoid a worse image.</summary>
    Auto,
}

/// <summary>
/// Capture a window's client area.
///
/// <see cref="CaptureClientArea"/> reads screen pixels (as the original Python
/// version did), so an occluded window cannot be captured. <see cref="CaptureClientAreaViaPrintWindow"/>
/// asks the window to render itself into a bitmap instead, which survives occlusion
/// on GDI/Chromium windows but can come back black on GPU-composited ones — callers
/// should check <see cref="IsMostlyBlack"/> before using it.
/// </summary>
public static class ScreenCapture
{
    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>Win 8.1+: also render DirectComposition / layered content.</summary>
    private const uint PwRenderFullContent = 0x00000002;

    public static Bitmap CaptureClientArea(IntPtr hwnd) => CaptureClientArea(hwnd, WindowCaptureMode.Screen);

    /// <summary>
    /// Capture with the configured mode. <see cref="WindowCaptureMode.Screen"/> is
    /// the original behaviour; <see cref="WindowCaptureMode.Print"/> and
    /// <see cref="WindowCaptureMode.Auto"/> try PrintWindow first and fall back to
    /// screen pixels whenever the window fails to render (black/blank/flat image).
    /// </summary>
    public static Bitmap CaptureClientArea(IntPtr hwnd, WindowCaptureMode mode)
    {
        if (mode == WindowCaptureMode.Screen) return CaptureFromScreen(hwnd);

        var printed = CaptureClientAreaViaPrintWindow(hwnd);
        if (printed is not null && !IsBlank(printed)) return printed;
        printed?.Dispose();
        return CaptureFromScreen(hwnd);
    }

    private static Bitmap CaptureFromScreen(IntPtr hwnd)
    {
        var area = NativeWindow.GetClientAreaOnScreen(hwnd);
        if (area.Width <= 0 || area.Height <= 0)
            throw new InvalidOperationException("window client area is not available");

        var bitmap = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb);
        bitmap.SetResolution(96f, 96f);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(area.Left, area.Top, 0, 0, new Size(area.Width, area.Height), CopyPixelOperation.SourceCopy);
        return bitmap;
    }

    /// <summary>
    /// True for a failed PrintWindow: almost all pixels near-black/near-white, or
    /// no meaningful luminance variation at all (a flat grey/white surface).
    /// </summary>
    public static bool IsBlank(Bitmap bitmap)
    {
        var step = Math.Max(1, Math.Min(bitmap.Width, bitmap.Height) / 24);
        var flat = 0;
        var total = 0;
        var min = 255;
        var max = 0;
        for (var y = step / 2; y < bitmap.Height; y += step)
        {
            for (var x = step / 2; x < bitmap.Width; x += step)
            {
                var pixel = bitmap.GetPixel(x, y);
                var lum = (pixel.R * 299 + pixel.G * 587 + pixel.B * 114) / 1000;
                if (lum < 12 || lum > 243) flat++;
                min = Math.Min(min, lum);
                max = Math.Max(max, lum);
                total++;
            }
        }
        return total == 0 || max - min < 25 || flat * 10 >= total * 9;
    }

    /// <summary>
    /// Render the window via <c>PrintWindow</c> and crop out its client area.
    /// Returns null when the call fails or the geometry cannot be reconciled.
    /// </summary>
    public static Bitmap? CaptureClientAreaViaPrintWindow(IntPtr hwnd)
    {
        var client = NativeWindow.GetClientAreaOnScreen(hwnd);
        if (client.Width <= 0 || client.Height <= 0) return null;
        if (!GetWindowRect(hwnd, out var window)) return null;

        var windowWidth = window.Right - window.Left;
        var windowHeight = window.Bottom - window.Top;
        if (windowWidth <= 0 || windowHeight <= 0) return null;

        using var full = new Bitmap(windowWidth, windowHeight, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(full))
        {
            var hdc = graphics.GetHdc();
            try
            {
                if (!PrintWindow(hwnd, hdc, PwRenderFullContent)) return null;
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }
        }

        var offsetX = client.Left - window.Left;
        var offsetY = client.Top - window.Top;
        if (offsetX < 0 || offsetY < 0 ||
            offsetX + client.Width > windowWidth || offsetY + client.Height > windowHeight) return null;

        var cropped = full.Clone(new Rectangle(offsetX, offsetY, client.Width, client.Height), PixelFormat.Format24bppRgb);
        cropped.SetResolution(96f, 96f);
        return cropped;
    }

    /// <summary>True when ≥90% of sampled pixels are near-black (a failed PrintWindow).</summary>
    public static bool IsMostlyBlack(Bitmap bitmap)
    {
        var step = Math.Max(1, Math.Min(bitmap.Width, bitmap.Height) / 24);
        var dark = 0;
        var total = 0;
        for (var y = step / 2; y < bitmap.Height; y += step)
        {
            for (var x = step / 2; x < bitmap.Width; x += step)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.R + pixel.G + pixel.B < 30) dark++;
                total++;
            }
        }
        return total == 0 || dark * 10 >= total * 9;
    }
}
