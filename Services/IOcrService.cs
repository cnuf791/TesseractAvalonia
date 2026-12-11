using TesseractAvalonia.Models;

namespace TesseractAvalonia.Services;

public interface IOcrService
{
    IReadOnlyList<OcrLine> Recognize(byte[] bgra, int width, int height);
}