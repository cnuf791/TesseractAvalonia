using Avalonia;

namespace TesseractAvalonia.Models;

public sealed record OcrWord(string Text, Rect Bounds);