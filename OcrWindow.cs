using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using System.Text;
using TesseractAvalonia.Models;
using TesseractAvalonia.Services;
using TesseractAvalonia.Views;


namespace TesseractAvalonia;

public class OcrWindow : Window
{
    private sealed record OcrWordBox(string Text, Rect Bounds, int LineIndex);
    private sealed record OcrLineBox(Rect Bounds, int First, int Last);

    private readonly List<OcrWordBox> _words = new();
    private readonly List<OcrLineBox> _lines = new();

    private readonly AppSettings _settings = new();
    private readonly IGlobalHotkeyService _hotkeyService;

    private readonly Canvas _canvas = new();
    private readonly Canvas _selectionLayer = new() { IsHitTestVisible = false };
    private readonly TextBox _resultBox = new();
    private readonly Button _captureButton = new() { Content = "Capture Screen & OCR" };
    private readonly Button _settingsButton = new() { Content = "Settings" };
    private readonly ScrollViewer _scroll = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    private int _anchor = -1;
    private int _caret = -1;
    private int _pressIndex = -1;
    private Point _pressPoint;
    private bool _dragging;
    private bool _moved;
    private bool _isCapturing;

    private static readonly IBrush WindowBg = new SolidColorBrush(Color.FromRgb(48, 48, 48));
    private static readonly IBrush PanelBg = new SolidColorBrush(Color.FromRgb(58, 58, 58));
    private static readonly IBrush CanvasBg = new SolidColorBrush(Color.FromRgb(62, 62, 62));
    private static readonly IBrush TextBoxBg = new SolidColorBrush(Color.FromRgb(40, 40, 40));
    private static readonly IBrush TextBoxBorder = new SolidColorBrush(Color.FromRgb(95, 95, 95));
    private static readonly IBrush ButtonBg = new SolidColorBrush(Color.FromRgb(72, 72, 72));
    private static readonly IBrush ButtonHoverBg = new SolidColorBrush(Color.FromRgb(90, 90, 90));
    private static readonly IBrush ButtonPressedBg = new SolidColorBrush(Color.FromRgb(105, 105, 105));
    private static readonly IBrush ButtonBorder = new SolidColorBrush(Color.FromRgb(110, 110, 110));
    private static readonly IBrush SplitterBg = new SolidColorBrush(Color.FromRgb(85, 85, 85));
    private static readonly IBrush TextForeground = new SolidColorBrush(Color.FromRgb(235, 235, 235));

    private static readonly IBrush SelectionBrush =
        new SolidColorBrush(Color.FromArgb(110, 0, 120, 215));

    //private static readonly IBrush LineStrokeBrush =
    //    new SolidColorBrush(Color.FromArgb(200, 0, 200, 0));

    private static readonly IBrush LineFillBrush =
        new SolidColorBrush(Color.FromArgb(15, 0, 255, 0));

    public OcrWindow(string _)
    {
        Title = "OCR Overlay – Screen Capture";
        Icon = new WindowIcon(
            AssetLoader.Open(new Uri("avares://TesseractAvalonia/Assets/ico.png"))
        );
        Width = 850;
        Height = 600;
        Background = WindowBg;
        Foreground = TextForeground;

        _hotkeyService = GlobalHotkeyService.Create(_settings.ShortcutKey);
        _hotkeyService.HotkeyPressed += OnGlobalHotkeyPressed;

        Closed += (_, _) => _hotkeyService.Dispose();

        _resultBox.AcceptsReturn = true;
        _resultBox.TextWrapping = TextWrapping.Wrap;
        _resultBox.FontFamily = new FontFamily("Consolas,monospace");
        _resultBox.FontSize = 13;
        _resultBox.IsReadOnly = false;
        _resultBox.Background = TextBoxBg;
        _resultBox.Foreground = TextForeground;
        _resultBox.BorderBrush = TextBoxBorder;
        _resultBox.BorderThickness = new Thickness(1);
        _resultBox.CaretBrush = Brushes.White;
        _resultBox.Padding = new Thickness(6, 4);
        _resultBox.SelectionBrush = new SolidColorBrush(Color.FromArgb(160, 0, 120, 215));
        _resultBox.SelectionForegroundBrush = Brushes.White;

        StyleTextBoxStates(_resultBox);

        var resultScroll = new ScrollViewer
        {
            Content = _resultBox,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = TextBoxBg,
            Padding = new Thickness(0)
        };

        StyleButton(_captureButton);
        StyleButton(_settingsButton);

        _captureButton.Click += async (_, _) => await CaptureAndOcrAsync();
        _settingsButton.Click += async (_, _) => await OpenSettingsAsync();

        var topBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(6),
            Background = PanelBg
        };
        topBar.Children.Add(_captureButton);
        topBar.Children.Add(_settingsButton);

        _canvas.Background = CanvasBg;
        _canvas.Cursor = new Cursor(StandardCursorType.Ibeam);
        _canvas.Focusable = true;

        _canvas.PointerPressed += OnPointerPressed;
        _canvas.PointerMoved += OnPointerMoved;
        _canvas.PointerReleased += OnPointerReleased;
        _canvas.PointerCaptureLost += (_, _) => _dragging = false;
        _canvas.KeyDown += OnKeyDown;

        _canvas.ContextMenu = new ContextMenu
        {
            Items =
            {
                new MenuItem { Header = "Copy", Command = new SimpleCommand(CopySelection) },
                new MenuItem { Header = "Select All", Command = new SimpleCommand(SelectAll) }
            }
        };

        _scroll.Content = _canvas;
        _scroll.Background = CanvasBg;

        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto,250"),
            Background = WindowBg
        };

        Grid.SetRow(topBar, 0);
        grid.Children.Add(topBar);

        Grid.SetRow(_scroll, 1);
        grid.Children.Add(_scroll);

        var splitter = new GridSplitter
        {
            Height = 6,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Background = SplitterBg,
            ResizeDirection = GridResizeDirection.Rows
        };
        Grid.SetRow(splitter, 2);
        grid.Children.Add(splitter);

        Grid.SetRow(resultScroll, 3);
        grid.Children.Add(resultScroll);

        Content = grid;
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings.Language = settings.Language;
        _settings.ShortcutKey = settings.ShortcutKey;
        _hotkeyService.UpdateKey(_settings.ShortcutKey);
    }

    private static void StyleButton(Button button)
    {
        button.Background = ButtonBg;
        button.Foreground = TextForeground;
        button.BorderBrush = ButtonBorder;
        button.BorderThickness = new Thickness(1);
        button.Padding = new Thickness(10, 4);
        button.CornerRadius = new CornerRadius(3);

        button.Styles.Add(new Style(x => x.OfType<Button>().Class(":pointerover").Template().OfType<ContentPresenter>())
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, ButtonHoverBg) }
        });

        button.Styles.Add(new Style(x => x.OfType<Button>().Class(":pressed").Template().OfType<ContentPresenter>())
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, ButtonPressedBg) }
        });

        button.Styles.Add(new Style(x => x.OfType<Button>().Class(":pointerover"))
        {
            Setters = { new Setter(Button.BackgroundProperty, ButtonHoverBg) }
        });

        button.Styles.Add(new Style(x => x.OfType<Button>().Class(":pressed"))
        {
            Setters = { new Setter(Button.BackgroundProperty, ButtonPressedBg) }
        });
    }

    private static void StyleTextBoxStates(TextBox box)
    {
        box.Styles.Add(new Style(x => x.OfType<TextBox>().Class(":pointerover"))
        {
            Setters =
            {
                new Setter(TextBox.BackgroundProperty, TextBoxBg),
                new Setter(TextBox.BorderBrushProperty, TextBoxBorder),
                new Setter(TextBox.ForegroundProperty, TextForeground)
            }
        });

        box.Styles.Add(new Style(x => x.OfType<TextBox>().Class(":focus"))
        {
            Setters =
            {
                new Setter(TextBox.BackgroundProperty, TextBoxBg),
                new Setter(TextBox.BorderBrushProperty, TextBoxBorder),
                new Setter(TextBox.ForegroundProperty, TextForeground)
            }
        });

        box.Styles.Add(new Style(x => x.OfType<TextBox>().Class(":focus-within"))
        {
            Setters =
            {
                new Setter(TextBox.BackgroundProperty, TextBoxBg),
                new Setter(TextBox.BorderBrushProperty, TextBoxBorder),
                new Setter(TextBox.ForegroundProperty, TextForeground)
            }
        });

        box.Styles.Add(new Style(x => x.OfType<TextBox>().Template().OfType<Border>())
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, TextBoxBg),
                new Setter(Border.BorderBrushProperty, TextBoxBorder)
            }
        });

        box.Styles.Add(new Style(x => x.OfType<TextBox>().Template().OfType<ScrollViewer>())
        {
            Setters =
            {
                new Setter(ScrollViewer.BackgroundProperty, TextBoxBg)
            }
        });

        box.Styles.Add(new Style(x => x.OfType<TextBox>().Class(":pointerover").Template().OfType<Border>())
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, TextBoxBg),
                new Setter(Border.BorderBrushProperty, TextBoxBorder)
            }
        });

        box.Styles.Add(new Style(x => x.OfType<TextBox>().Class(":focus").Template().OfType<Border>())
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, TextBoxBg),
                new Setter(Border.BorderBrushProperty, TextBoxBorder)
            }
        });
    }

    private void OnGlobalHotkeyPressed()
    {
        _ = Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (!_isCapturing)
            {
                await CaptureAndOcrAsync();
            }
        });
    }

    private async Task OpenSettingsAsync()
    {
        var dialog = new SettingsWindow(_settings);
        await dialog.ShowDialog(this);
        if (dialog.IsSaved)
        {
            _settings.Language = dialog.ResultSettings.Language;
            _settings.ShortcutKey = dialog.ResultSettings.ShortcutKey;
            _hotkeyService.UpdateKey(_settings.ShortcutKey);
            _resultBox.Text = $"Settings updated: Lang={_settings.Language}, Key={_settings.ShortcutKey}";
        }
    }

    private async Task CaptureAndOcrAsync()
    {
        if (_isCapturing)
            return;

        _isCapturing = true;
        _captureButton.IsEnabled = false;
        _settingsButton.IsEnabled = false;
        _resultBox.Text = "Capturing screen...";
        ClearOverlay();

        try
        {
            WindowState = WindowState.Minimized;
            await Task.Delay(300);

            var fullScreen = await Task.Run(() => ScreenCaptureService.CapturePrimaryScreen());

            var selector = new RegionSelectionWindow(fullScreen);
            selector.Show();
            var cropped = await selector.WaitForSelectionAsync();

            Show();
            WindowState = WindowState.Normal;
            Activate();
            await Task.Delay(100);

            if (cropped is null)
            {
                _resultBox.Text = "Selection cancelled.";
                return;
            }

            _resultBox.Text = $"Selected {cropped.Width}x{cropped.Height}. Running OCR ({_settings.Language})...";

            string tessData = System.IO.Path.Combine(AppContext.BaseDirectory, "TrainedModels");
            using var ocr = new TesseractOcrService(tessData, _settings.Language);

            var rawLines = await Task.Run(() =>
                ocr.Recognize(cropped.Bgra, cropped.Width, cropped.Height));

            using var pngStream = new MemoryStream(cropped.PngBytes);
            var bitmap = new Bitmap(pngStream);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                BuildWordModel(rawLines);
                RenderImageAndBoxes(bitmap, cropped.Width, cropped.Height);
                UpdateResultText();
                _canvas.Focus();
            });
        }
        catch (Exception ex)
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
            _resultBox.Text = $"Error: {ex.Message}\n\n{ex.StackTrace}";
        }
        finally
        {
            _captureButton.IsEnabled = true;
            _settingsButton.IsEnabled = true;
            _isCapturing = false;
        }
    }

    private void ClearOverlay()
    {
        _words.Clear();
        _lines.Clear();
        _anchor = _caret = -1;
        _canvas.Children.Clear();
        _selectionLayer.Children.Clear();
    }

    private void BuildWordModel(IReadOnlyList<OcrLine> rawLines)
    {
        _words.Clear();
        _lines.Clear();

        foreach (var line in rawLines)
        {
            if (line.Words.Count == 0) continue;

            int first = _words.Count;
            int lineIndex = _lines.Count;

            foreach (var w in line.Words.OrderBy(w => w.Bounds.X))
                _words.Add(new OcrWordBox(w.Text, w.Bounds, lineIndex));

            int last = _words.Count - 1;

            var lineBounds = _words[first].Bounds;
            for (int i = first + 1; i <= last; i++)
                lineBounds = lineBounds.Union(_words[i].Bounds);

            _lines.Add(new OcrLineBox(lineBounds, first, last));
        }
    }

    private void RenderImageAndBoxes(Bitmap bitmap, int imgW, int imgH)
    {
        _canvas.Children.Clear();
        _canvas.Width = imgW;
        _canvas.Height = imgH;

        var image = new Image
        {
            Source = bitmap,
            Width = imgW,
            Height = imgH,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(image);

        const double PadX = 8;
        const double PadY = 6;

        foreach (var line in _lines)
        {
            double minX = Math.Max(0, line.Bounds.X - PadX);
            double minY = Math.Max(0, line.Bounds.Y - PadY);
            double maxX = Math.Min(imgW, line.Bounds.Right + PadX);
            double maxY = Math.Min(imgH, line.Bounds.Bottom + PadY);

            var rect = new Rectangle
            {
                Width = Math.Max(10, maxX - minX),
                Height = Math.Max(10, maxY - minY),
                Fill = LineFillBrush,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(rect, minX);
            Canvas.SetTop(rect, minY);
            _canvas.Children.Add(rect);
        }

        _canvas.Children.Add(_selectionLayer);
    }

    private void UpdateResultText()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Words: {_words.Count}   Lines: {_lines.Count}");
        sb.AppendLine(new string('-', 40));

        foreach (var line in _lines)
        {
            sb.AppendLine(string.Join(" ",
                _words.Skip(line.First).Take(line.Last - line.First + 1).Select(w => w.Text)));
        }
        _resultBox.Text = sb.ToString();
    }

    private static double Distance(double v, double min, double max)
        => v < min ? min - v : v > max ? v - max : 0;

    private int HitTestWord(Point p)
    {
        if (_words.Count == 0) return -1;

        int bestIndex = -1;
        double bestScore = double.MaxValue;
        for (int i = 0; i < _words.Count; i++)
        {
            var b = _words[i].Bounds;

            double dy = Distance(p.Y, b.Y, b.Bottom);
            double dx = Distance(p.X, b.X, b.Right);

            double score = (dy * dy * 10000) + (dx * dx);

            if (score < bestScore)
            {
                bestScore = score;
                bestIndex = i;
            }
        }

        if (bestScore > 10000) return -1;

        return bestIndex;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_canvas).Properties.IsLeftButtonPressed) return;

        _canvas.Focus();
        var p = e.GetPosition(_canvas);
        int idx = HitTestWord(p);
        if (idx < 0)
        {
            _anchor = _caret = -1;
            RenderSelection();
            return;
        }

        e.Handled = true;
        int clickCount = e.ClickCount;

        if (clickCount == 2)
        {
            _anchor = _caret = idx;
            RenderSelection();
            return;
        }

        if (clickCount >= 3)
        {
            var l = _lines[_words[idx].LineIndex];
            _anchor = l.First;
            _caret = l.Last;
            RenderSelection();
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && _anchor >= 0)
        {
            _caret = idx;
            RenderSelection();
            return;
        }

        _pressPoint = p;
        _pressIndex = idx;
        _moved = false;
        _dragging = true;
        e.Pointer.Capture(_canvas);
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_dragging) return;

        var p = e.GetPosition(_canvas);

        const double MinDrag = 4.0;
        if (!_moved &&
            Math.Abs(p.X - _pressPoint.X) < MinDrag &&
            Math.Abs(p.Y - _pressPoint.Y) < MinDrag)
            return;

        int idx = HitTestWord(p);
        if (idx < 0) return;

        _moved = true;
        _anchor = _pressIndex;
        _caret = idx;
        RenderSelection();
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging) return;

        bool moved = _moved;
        _dragging = false;
        e.Pointer.Capture(null);

        if (!moved)
        {
            _anchor = _caret = -1;
            RenderSelection();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (e.Key == Key.C)
            {
                CopySelection();
                e.Handled = true;
            }
            else if (e.Key == Key.A)
            {
                SelectAll();
                e.Handled = true;
            }
        }
    }

    private void SelectAll()
    {
        if (_words.Count == 0) return;
        _anchor = 0;
        _caret = _words.Count - 1;
        RenderSelection();
    }

    private void RenderSelection()
    {
        _selectionLayer.Children.Clear();
        if (_anchor < 0 || _caret < 0) return;

        int start = Math.Min(_anchor, _caret);
        int end = Math.Max(_anchor, _caret);

        const double PadX = 1.5;
        const double PadY = 1.5;

        for (int i = start; i <= end; i++)
        {
            var w = _words[i];

            double x = w.Bounds.X - PadX;
            double y = w.Bounds.Y - PadY;
            double width = Math.Max(1.0, w.Bounds.Width + (PadX * 2));
            double height = Math.Max(1.0, w.Bounds.Height + (PadY * 2));

            var rect = new Rectangle
            {
                Width = width,
                Height = height,
                Fill = SelectionBrush,
                IsHitTestVisible = false
            };

            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);

            _selectionLayer.Children.Add(rect);
        }
    }

    private string GetSelectedText()
    {
        if (_anchor < 0 || _caret < 0) return string.Empty;

        int start = Math.Min(_anchor, _caret);
        int end = Math.Max(_anchor, _caret);
        var sb = new StringBuilder();

        for (int i = start; i <= end; i++)
        {
            if (i > start)
                sb.Append(_words[i].LineIndex == _words[i - 1].LineIndex ? " " : Environment.NewLine);
            sb.Append(_words[i].Text);
        }
        return sb.ToString();
    }

    private async void CopySelection()
    {
        var text = GetSelectedText();
        if (string.IsNullOrEmpty(text)) return;

        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel?.Clipboard != null)
                await topLevel.Clipboard.SetTextAsync(text);
        }
        catch
        {
        }
    }
}

file sealed class SimpleCommand : System.Windows.Input.ICommand
{
    private readonly Action _execute;
    public SimpleCommand(Action execute) => _execute = execute;
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => _execute();
    public event EventHandler? CanExecuteChanged { add { } remove { } }
}