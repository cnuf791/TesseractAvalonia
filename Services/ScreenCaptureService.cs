using System.Diagnostics;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace TesseractAvalonia.Services;

public sealed record CapturedImage(byte[] Bgra, int Width, int Height, byte[] PngBytes)
{
    public CapturedImage Crop(int x, int y, int width, int height)
    {
        using var fullBmp = SKBitmap.Decode(PngBytes)
            ?? throw new InvalidOperationException("Failed to decode captured screen.");

        int safeX = Math.Clamp(x, 0, Math.Max(0, fullBmp.Width - 1));
        int safeY = Math.Clamp(y, 0, Math.Max(0, fullBmp.Height - 1));
        int safeW = Math.Clamp(width, 1, Math.Max(1, fullBmp.Width - safeX));
        int safeH = Math.Clamp(height, 1, Math.Max(1, fullBmp.Height - safeY));

        var subsetRect = new SKRectI(safeX, safeY, safeX + safeW, safeY + safeH);
        using var croppedBmp = new SKBitmap(safeW, safeH, SKColorType.Bgra8888, SKAlphaType.Premul);
        if (!fullBmp.ExtractSubset(croppedBmp, subsetRect))
            throw new InvalidOperationException("ExtractSubset failed.");

        using var img = SKImage.FromBitmap(croppedBmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        byte[] croppedPng = data.ToArray();
        byte[] croppedBgra = ExtractTightBgra(croppedBmp);

        return new CapturedImage(croppedBgra, safeW, safeH, croppedPng);
    }

    private static byte[] ExtractTightBgra(SKBitmap bmp)
    {
        using var bgraBmp = bmp.ColorType == SKColorType.Bgra8888
            ? bmp.Copy()
            : bmp.Copy(SKColorType.Bgra8888);

        int w = bgraBmp.Width;
        int h = bgraBmp.Height;
        int stride = w * 4;
        int rowBytes = bgraBmp.RowBytes;
        IntPtr ptr = bgraBmp.GetPixels();

        byte[] result = new byte[stride * h];
        for (int y = 0; y < h; y++)
        {
            Marshal.Copy(IntPtr.Add(ptr, y * rowBytes), result, y * stride, stride);
        }
        return result;
    }
}

public static class ScreenCaptureService
{
    public static CapturedImage CapturePrimaryScreen()
    {
        if (OperatingSystem.IsWindows())
            return CaptureWindowsPrimaryScreen();
        if (OperatingSystem.IsMacOS())
            return CaptureMacOsPrimaryScreen();
        if (OperatingSystem.IsLinux())
            return CaptureLinuxPrimaryScreen();

        throw new PlatformNotSupportedException("Unsupported operating system.");
    }

    private static CapturedImage CaptureMacOsPrimaryScreen()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"cap_{Guid.NewGuid():N}.png");
        try
        {
            var psi = new ProcessStartInfo("screencapture", $"-x \"{tempPath}\"")
            {
                RedirectStandardError = true,
                UseShellExecute = false
            };
            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start screencapture.");
            proc.WaitForExit();

            if (!File.Exists(tempPath))
                throw new InvalidOperationException("macOS screen capture failed.");

            byte[] pngBytes = File.ReadAllBytes(tempPath);
            using var bmp = SKBitmap.Decode(pngBytes) ?? throw new InvalidOperationException("SKBitmap.Decode failed.");
            using var bgraBmp = bmp.Copy(SKColorType.Bgra8888) ?? throw new InvalidOperationException("Copy to Bgra8888 failed.");

            int w = bgraBmp.Width;
            int h = bgraBmp.Height;
            int stride = w * 4;
            int rowBytes = bgraBmp.RowBytes;
            IntPtr ptr = bgraBmp.GetPixels();

            byte[] bgra = new byte[stride * h];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(IntPtr.Add(ptr, y * rowBytes), bgra, y * stride, stride);
            }

            return new CapturedImage(bgra, w, h, pngBytes);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    private static CapturedImage CaptureLinuxPrimaryScreen()
    {
        throw new PlatformNotSupportedException("Linux screen capture is not implemented.");
    }

    private static CapturedImage CaptureWindowsPrimaryScreen()
    {
        int w = GetSystemMetrics(SM_CXSCREEN);
        int h = GetSystemMetrics(SM_CYSCREEN);

        IntPtr hdcScreen = GetDC(IntPtr.Zero);
        IntPtr hdcMem = CreateCompatibleDC(hdcScreen);
        IntPtr hBitmap = CreateCompatibleBitmap(hdcScreen, w, h);
        IntPtr hOld = SelectObject(hdcMem, hBitmap);

        try
        {
            BitBlt(hdcMem, 0, 0, w, h, hdcScreen, 0, 0, SRCCOPY);

            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = w,
                    biHeight = -h,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = BI_RGB
                }
            };

            int stride = w * 4;
            byte[] buffer = new byte[stride * h];
            IntPtr pBits = Marshal.AllocHGlobal(buffer.Length);
            try
            {
                GetDIBits(hdcMem, hBitmap, 0, (uint)h, pBits, ref bmi, DIB_RGB_COLORS);
                Marshal.Copy(pBits, buffer, 0, buffer.Length);
            }
            finally
            {
                Marshal.FreeHGlobal(pBits);
            }

            // Force alpha channel to 255 (opaque) so Premul/Opaque never corrupts RGB bytes
            for (int i = 3; i < buffer.Length; i += 4)
            {
                buffer[i] = 255;
            }

            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque);
            using var skBmp = new SKBitmap(info);
            IntPtr dstPtr = skBmp.GetPixels();
            int dstRowBytes = skBmp.RowBytes;

            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(buffer, y * stride, IntPtr.Add(dstPtr, y * dstRowBytes), stride);
            }

            using var img = SKImage.FromBitmap(skBmp);
            using var pngData = img.Encode(SKEncodedImageFormat.Png, 100);

            return new CapturedImage(buffer, w, h, pngData.ToArray());
        }
        finally
        {
            SelectObject(hdcMem, hOld);
            DeleteObject(hBitmap);
            DeleteDC(hdcMem);
            ReleaseDC(IntPtr.Zero, hdcScreen);
        }
    }

    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const uint SRCCOPY = 0x00CC0020;
    private const uint BI_RGB = 0;
    private const uint DIB_RGB_COLORS = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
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
    }

    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int w, int h);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(
        IntPtr hdcDest, int xDest, int yDest, int w, int h,
        IntPtr hdcSrc, int xSrc, int ySrc, uint rop);
    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(
        IntPtr hdc, IntPtr hBitmap, uint start, uint lines,
        IntPtr bits, ref BITMAPINFO bmi, uint usage);
}