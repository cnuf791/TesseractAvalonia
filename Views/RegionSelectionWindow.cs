using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TesseractAvalonia.Services;

namespace TesseractAvalonia.Views;

public sealed class RegionSelectionWindow : Window
{
    private readonly CapturedImage _captured;
    private readonly Canvas _overlayCanvas;
    private readonly Border _selectionBox;
    private readonly TaskCompletionSource<CapturedImage?> _tcs = new();

    private Point? _startPoint;
    private Rect _currentRect;

    public RegionSelectionWindow(CapturedImage captured)
    {
        _captured = captured;

        SystemDecorations = SystemDecorations.None;
        WindowState = WindowState.FullScreen;
        Topmost = true;
        CanResize = false;
        ShowInTaskbar = false;
        Cursor = new Cursor(StandardCursorType.Cross);

        using var ms = new MemoryStream(captured.PngBytes);
        var backgroundImage = new Image
        {
            Source = new Bitmap(ms),
            Stretch = Stretch.Fill
        };

        var dimLayer = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)),
            IsHitTestVisible = false
        };

        _selectionBox = new Border
        {
            BorderBrush = Brushes.DeepSkyBlue,
            BorderThickness = new Thickness(2),
            Background = new SolidColorBrush(Color.FromArgb(45, 0, 191, 255)),
            IsVisible = false
        };

        _overlayCanvas = new Canvas
        {
            Background = Brushes.Transparent
        };
        _overlayCanvas.Children.Add(dimLayer);
        _overlayCanvas.Children.Add(_selectionBox);

        var root = new Grid();
        root.Children.Add(backgroundImage);
        root.Children.Add(_overlayCanvas);
        Content = root;

        _overlayCanvas.PointerPressed += OnPointerPressed;
        _overlayCanvas.PointerMoved += OnPointerMoved;
        _overlayCanvas.PointerReleased += OnPointerReleased;
        KeyDown += OnKeyDown;
        Closed += (_, _) => _tcs.TrySetResult(null);
    }

    public Task<CapturedImage?> WaitForSelectionAsync() => _tcs.Task;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _tcs.TrySetResult(null);
            Close();
        }
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        _startPoint = e.GetPosition(_overlayCanvas);
        _currentRect = new Rect(_startPoint.Value, new Size(0, 0));
        UpdateSelectionVisual(_currentRect);
        _selectionBox.IsVisible = true;
        e.Pointer.Capture(_overlayCanvas);
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_startPoint is null)
            return;

        var current = e.GetPosition(_overlayCanvas);
        double x = Math.Min(_startPoint.Value.X, current.X);
        double y = Math.Min(_startPoint.Value.Y, current.Y);
        double w = Math.Abs(current.X - _startPoint.Value.X);
        double h = Math.Abs(current.Y - _startPoint.Value.Y);

        _currentRect = new Rect(x, y, w, h);
        UpdateSelectionVisual(_currentRect);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_startPoint is null)
            return;

        e.Pointer.Capture(null);
        _startPoint = null;

        if (_currentRect.Width < 5 || _currentRect.Height < 5)
        {
            _selectionBox.IsVisible = false;
            return;
        }

        double canvasW = Math.Max(1, _overlayCanvas.Bounds.Width);
        double canvasH = Math.Max(1, _overlayCanvas.Bounds.Height);

        double scaleX = _captured.Width / canvasW;
        double scaleY = _captured.Height / canvasH;

        int cropX = (int)Math.Round(_currentRect.X * scaleX);
        int cropY = (int)Math.Round(_currentRect.Y * scaleY);
        int cropW = (int)Math.Round(_currentRect.Width * scaleX);
        int cropH = (int)Math.Round(_currentRect.Height * scaleY);

        var cropped = _captured.Crop(cropX, cropY, cropW, cropH);
        _tcs.TrySetResult(cropped);
        Close();
    }

    private void UpdateSelectionVisual(Rect rect)
    {
        Canvas.SetLeft(_selectionBox, rect.X);
        Canvas.SetTop(_selectionBox, rect.Y);
        _selectionBox.Width = rect.Width;
        _selectionBox.Height = rect.Height;
    }
}