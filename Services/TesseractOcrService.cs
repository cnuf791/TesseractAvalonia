using System.Runtime.InteropServices;
using SkiaSharp;
using Tesseract;
using TesseractAvalonia.Models;
using AvaloniaRect = Avalonia.Rect;

namespace TesseractAvalonia.Services;

public sealed class TesseractOcrService : IOcrService, IDisposable
{
    private readonly TesseractEngine _engine;

    public TesseractOcrService(string tessDataPath, string lang = "eng")
    {
        _engine = new TesseractEngine(tessDataPath, lang, EngineMode.LstmOnly);
    }

    public IReadOnlyList<OcrLine> Recognize(byte[] bgra, int width, int height)
    {
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var bmp = new SKBitmap(info);

        int stride = width * 4;
        int rowBytes = bmp.RowBytes;
        IntPtr dstPtr = bmp.GetPixels();

        for (int y = 0; y < height; y++)
        {
            Marshal.Copy(bgra, y * stride, IntPtr.Add(dstPtr, y * rowBytes), stride);
        }

        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        byte[] png = data.ToArray();

        using var pix = Pix.LoadFromMemory(png);
        using var page = _engine.Process(pix, PageSegMode.Auto);
        using var iter = page.GetIterator();

        iter.Begin();

        var lines = new List<OcrLine>();
        var currentWords = new List<OcrWord>();
        int curTop = 0, curBottom = 0;

        do
        {
            if (!iter.TryGetBoundingBox(PageIteratorLevel.Word, out var r)) continue;

            string text = (iter.GetText(PageIteratorLevel.Word) ?? string.Empty).Trim();
            if (text.Length == 0) continue;

            var rect = new AvaloniaRect(r.X1, r.Y1, r.X2 - r.X1, r.Y2 - r.Y1);

            if (currentWords.Count == 0)
            {
                curTop = r.Y1;
                curBottom = r.Y2;
            }
            else
            {
                int midY = (r.Y1 + r.Y2) / 2;
                if (midY < curTop || midY > curBottom)
                {
                    lines.Add(new OcrLine(currentWords));
                    currentWords = new List<OcrWord>();
                    curTop = r.Y1;
                    curBottom = r.Y2;
                }
                else
                {
                    if (r.Y1 < curTop) curTop = r.Y1;
                    if (r.Y2 > curBottom) curBottom = r.Y2;
                }
            }

            currentWords.Add(new OcrWord(text, rect));
        } while (iter.Next(PageIteratorLevel.Word));

        if (currentWords.Count > 0)
            lines.Add(new OcrLine(currentWords));

        return lines;
    }

    public void Dispose() => _engine.Dispose();
}