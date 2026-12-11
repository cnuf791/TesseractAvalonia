using Avalonia;

namespace TesseractAvalonia.Models;

public sealed record OcrLine(IReadOnlyList<OcrWord> Words);

public sealed class OcrBlock
{
    public Rect Bounds { get; set; }
    public List<(OcrLine Line, Rect Bounds)> Items { get; } = new();
}