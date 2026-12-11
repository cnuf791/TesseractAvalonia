using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TesseractAvalonia.Models;

namespace TesseractAvalonia.Views;

public sealed class SettingsWindow : Window
{
    private readonly ComboBox _langComboBox;
    private readonly ComboBox _shortcutComboBox;
    private readonly string _modelsDir;

    private readonly ComboBox _availableModelsComboBox;
    private readonly TextBox _customUrlTextBox;
    private readonly Button _downloadButton;
    private readonly ProgressBar _downloadProgressBar;
    private readonly TextBlock _downloadStatusText;
    private readonly Button _browseFileButton;
    private readonly Button _deleteModelButton;

    private readonly List<(string Code, string DisplayName)> _availableModels = new()
    {
        ("eng", "English"),
        ("fas", "Persian (Farsi)"),
        ("ara", "Arabic"),
        ("fra", "French"),
        ("deu", "German"),
        ("chi_sim", "Chinese Simplified"),
        ("jpn", "Japanese"),
        ("rus", "Russian")
    };

    private static readonly IBrush BgWindow = new SolidColorBrush(Color.Parse("#2B2D31"));
    private static readonly IBrush BgPanel = new SolidColorBrush(Color.Parse("#313338"));
    private static readonly IBrush BgInput = new SolidColorBrush(Color.Parse("#3A3D44"));
    private static readonly IBrush FgPrimary = new SolidColorBrush(Color.Parse("#E8E8EA"));
    private static readonly IBrush FgMuted = new SolidColorBrush(Color.Parse("#A0A3AB"));
    private static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#6C8CF5"));
    private static readonly IBrush AccentHover = new SolidColorBrush(Color.Parse("#7E9CF7"));
    private static readonly IBrush Danger = new SolidColorBrush(Color.Parse("#E06C75"));
    private static readonly IBrush DangerHover = new SolidColorBrush(Color.Parse("#EC8189"));
    private static readonly IBrush BorderSoft = new SolidColorBrush(Color.Parse("#4A4D55"));

    public AppSettings ResultSettings { get; private set; }
    public bool IsSaved { get; private set; }

    public SettingsWindow(AppSettings current)
    {
        ResultSettings = new AppSettings
        {
            Language = current.Language,
            ShortcutKey = current.ShortcutKey
        };

        _modelsDir = Path.Combine(AppContext.BaseDirectory, "TrainedModels");

        Title = "OCR Settings & Models";
        Width = 500;
        Height = 600;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = BgWindow;

        var languages = GetAvailableLanguages();
        _langComboBox = CreateComboBox(languages, languages.Contains(current.Language) ? current.Language : languages.FirstOrDefault() ?? "eng");

        var shortcuts = new[] { "F9", "F8", "F6" };
        _shortcutComboBox = CreateComboBox(shortcuts, shortcuts.Contains(current.ShortcutKey) ? current.ShortcutKey : "F9");

        _availableModelsComboBox = CreateComboBox(
            _availableModels.Select(m => $"{m.DisplayName} ({m.Code})").ToList(),
            0);

        _downloadButton = CreateButton("Download Selected Model", Accent, AccentHover);
        _downloadButton.Click += OnDownloadSelectedModelClick;

        _customUrlTextBox = new TextBox
        {
            Watermark = "Paste custom .traineddata URL...",
            Margin = new Thickness(0, 0, 0, 8),
            Background = BgInput,
            Foreground = FgPrimary,
            BorderBrush = BorderSoft,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8),
            CornerRadius = new CornerRadius(6),
            FontSize = 13
        };

        var customUrlDownloadBtn = CreateButton("Download from URL", Accent, AccentHover);
        customUrlDownloadBtn.Click += OnDownloadCustomUrlClick;

        _browseFileButton = CreateButton("Browse Local File", BgInput, BorderSoft);
        _browseFileButton.Click += OnBrowseFileClick;

        _downloadProgressBar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Height = 22,
            ShowProgressText = true,
            Margin = new Thickness(0, 0, 0, 6),
            Background = BgInput,
            Foreground = Accent
        };

        _downloadStatusText = new TextBlock
        {
            Text = "Ready",
            FontSize = 12,
            Foreground = FgMuted
        };

        _deleteModelButton = CreateButton("Delete Selected Language Model", Danger, DangerHover);
        _deleteModelButton.Click += OnDeleteModelClick;

        var separator = new Border
        {
            Height = 1,
            Background = BorderSoft,
            Margin = new Thickness(0, 12, 0, 12)
        };

        var downloadTitle = new TextBlock
        {
            Text = "Download / Manage Models",
            FontWeight = FontWeight.SemiBold,
            FontSize = 14,
            Foreground = FgPrimary,
            Margin = new Thickness(0, 0, 0, 10)
        };

        var grid = new Grid
        {
            Margin = new Thickness(20),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto,*"),
            ColumnDefinitions = new ColumnDefinitions("130,*")
        };

        AddLabeledRow(grid, 0, "OCR Language:", _langComboBox);
        AddLabeledRow(grid, 1, "Shortcut Key:", _shortcutComboBox);

        Grid.SetRow(separator, 2);
        Grid.SetColumnSpan(separator, 2);
        grid.Children.Add(separator);

        Grid.SetRow(downloadTitle, 3);
        Grid.SetColumnSpan(downloadTitle, 2);
        grid.Children.Add(downloadTitle);

        AddLabeledRow(grid, 4, "Available Models:", _availableModelsComboBox);

        Grid.SetRow(_downloadButton, 5);
        Grid.SetColumnSpan(_downloadButton, 2);
        grid.Children.Add(_downloadButton);

        Grid.SetRow(_customUrlTextBox, 6);
        Grid.SetColumnSpan(_customUrlTextBox, 2);
        grid.Children.Add(_customUrlTextBox);

        var urlBtnPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 12)
        };
        urlBtnPanel.Children.Add(customUrlDownloadBtn);
        urlBtnPanel.Children.Add(_browseFileButton);
        Grid.SetRow(urlBtnPanel, 7);
        Grid.SetColumnSpan(urlBtnPanel, 2);
        grid.Children.Add(urlBtnPanel);

        var progressPanel = new StackPanel { Spacing = 4 };
        progressPanel.Children.Add(_downloadProgressBar);
        progressPanel.Children.Add(_downloadStatusText);
        Grid.SetRow(progressPanel, 8);
        Grid.SetColumnSpan(progressPanel, 2);
        grid.Children.Add(progressPanel);

        Grid.SetRow(_deleteModelButton, 9);
        Grid.SetColumnSpan(_deleteModelButton, 2);
        grid.Children.Add(_deleteModelButton);

        var saveButton = CreateButton("Save", Accent, AccentHover);
        saveButton.Width = 90;
        saveButton.Click += OnSaveClick;

        var cancelButton = CreateButton("Cancel", BgInput, BorderSoft);
        cancelButton.Width = 90;
        cancelButton.Click += (_, _) => Close();

        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(20, 0, 20, 20)
        };
        buttonPanel.Children.Add(cancelButton);
        buttonPanel.Children.Add(saveButton);

        var mainPanel = new DockPanel { Background = BgWindow };
        DockPanel.SetDock(buttonPanel, Dock.Bottom);
        mainPanel.Children.Add(buttonPanel);
        mainPanel.Children.Add(grid);

        Content = mainPanel;
    }

    private static ComboBox CreateComboBox(IEnumerable<string> items, object selected)
    {
        return new ComboBox
        {
            ItemsSource = items,
            SelectedItem = selected,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = BgInput,
            Foreground = FgPrimary,
            BorderBrush = BorderSoft,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 6),
            CornerRadius = new CornerRadius(6),
            FontSize = 13,
            Margin = new Thickness(0, 0, 0, 10)
        };
    }

    private static Button CreateButton(string text, IBrush bg, IBrush hoverBg)
    {
        var btn = new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = bg,
            Foreground = FgPrimary,
            BorderBrush = hoverBg,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8),
            CornerRadius = new CornerRadius(6),
            FontSize = 13,
            FontWeight = FontWeight.Medium,
            Margin = new Thickness(0, 0, 0, 8)
        };

        btn.PointerEntered += (_, _) => btn.Background = hoverBg;
        btn.PointerExited += (_, _) => btn.Background = bg;

        return btn;
    }

    private static void AddLabeledRow(Grid grid, int row, string labelText, Control input)
    {
        var label = new TextBlock
        {
            Text = labelText,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = FgMuted,
            FontSize = 13,
            Margin = new Thickness(0, 0, 12, 10)
        };
        Grid.SetRow(label, row);
        Grid.SetColumn(label, 0);
        grid.Children.Add(label);

        Grid.SetRow(input, row);
        Grid.SetColumn(input, 1);
        grid.Children.Add(input);
    }

    private async void OnDownloadSelectedModelClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_availableModelsComboBox.SelectedIndex < 0) return;
        var selected = _availableModels[_availableModelsComboBox.SelectedIndex];
        string url = $"https://raw.githubusercontent.com/tesseract-ocr/tessdata_best/main/{selected.Code}.traineddata";
        await DownloadFileAsync(url, $"{selected.Code}.traineddata");
    }

    private async void OnDownloadCustomUrlClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        string url = _customUrlTextBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http"))
        {
            await ShowSimpleMessage("Please enter a valid URL starting with http/https.");
            return;
        }

        string fileName;
        try
        {
            var uri = new Uri(url);
            fileName = Path.GetFileName(uri.LocalPath);
            if (!fileName.EndsWith(".traineddata", StringComparison.OrdinalIgnoreCase))
            {
                await ShowSimpleMessage("The URL must point to a .traineddata file.");
                return;
            }
        }
        catch
        {
            await ShowSimpleMessage("Invalid URL format.");
            return;
        }

        await DownloadFileAsync(url, fileName);
    }

    private async void OnBrowseFileClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var storageProvider = this.StorageProvider;
        if (!storageProvider.CanOpen) return;

        var options = new FilePickerOpenOptions
        {
            Title = "Select a .traineddata file",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Tesseract Model") { Patterns = new[] { "*.traineddata" } } }
        };

        var files = await storageProvider.OpenFilePickerAsync(options);
        if (files.Count == 0) return;

        var file = files[0];
        string sourcePath = file.Path.LocalPath;

        if (!sourcePath.EndsWith(".traineddata", StringComparison.OrdinalIgnoreCase))
        {
            await ShowSimpleMessage("Selected file is not a .traineddata file.");
            return;
        }

        try
        {
            Directory.CreateDirectory(_modelsDir);
            string destPath = Path.Combine(_modelsDir, Path.GetFileName(sourcePath));

            if (File.Exists(destPath))
            {
                bool overwrite = await ShowConfirmDialog("File Exists", $"Model '{Path.GetFileName(destPath)}' already exists. Overwrite?");
                if (!overwrite) return;
            }

            File.Copy(sourcePath, destPath, overwrite: true);
            RefreshLanguageList();
            _downloadStatusText.Text = $"Copied: {Path.GetFileName(destPath)}";
        }
        catch (Exception ex)
        {
            await ShowSimpleMessage($"Failed to copy file: {ex.Message}");
        }
    }

    private async Task DownloadFileAsync(string url, string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) fileName = "downloaded.traineddata";

        _downloadButton.IsEnabled = false;
        _browseFileButton.IsEnabled = false;
        _downloadProgressBar.Value = 0;
        _downloadStatusText.Text = "Starting download...";

        string destPath = Path.Combine(_modelsDir, fileName);
        string tempPath = destPath + ".tmp";

        try
        {
            Directory.CreateDirectory(_modelsDir);

            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromMinutes(10);

            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            long totalBytes = response.Content.Headers.ContentLength ?? -1;
            long downloadedBytes = 0;
            byte[] buffer = new byte[81920];

            await using (var contentStream = await response.Content.ReadAsStreamAsync())
            await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                int bytesRead;
                while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                {
                    await fileStream.WriteAsync(buffer, 0, bytesRead);
                    downloadedBytes += bytesRead;

                    if (totalBytes > 0)
                    {
                        double percent = (double)downloadedBytes / totalBytes * 100;
                        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            _downloadProgressBar.Value = percent;
                            _downloadStatusText.Text = $"Downloading... {percent:0.0}% ({FormatBytes(downloadedBytes)} / {FormatBytes(totalBytes)})";
                        });
                    }
                    else
                    {
                        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            _downloadStatusText.Text = $"Downloading... {FormatBytes(downloadedBytes)} (Unknown total)";
                        });
                    }
                }
            }

            if (File.Exists(destPath)) File.Delete(destPath);
            File.Move(tempPath, destPath);

            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                _downloadProgressBar.Value = 100;
                _downloadStatusText.Text = $"Completed: {fileName}";
                RefreshLanguageList();
            });
        }
        catch (Exception ex)
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { }
            }
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                _downloadStatusText.Text = $"Error: {ex.Message}";
                _downloadProgressBar.Value = 0;
            });
        }
        finally
        {
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                _downloadButton.IsEnabled = true;
                _browseFileButton.IsEnabled = true;
            });
        }
    }

    private async void OnDeleteModelClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        string? selectedLang = _langComboBox.SelectedItem?.ToString();
        if (string.IsNullOrEmpty(selectedLang) || selectedLang == "eng")
        {
            await ShowSimpleMessage("Cannot delete the default 'eng' model or no model selected.");
            return;
        }

        string filePath = Path.Combine(_modelsDir, $"{selectedLang}.traineddata");
        if (!File.Exists(filePath))
        {
            await ShowSimpleMessage($"Model file for '{selectedLang}' not found.");
            return;
        }

        bool confirmed = await ShowConfirmDialog("Confirm Delete",
            $"Are you sure you want to delete the model for '{selectedLang}'?\nThis action cannot be undone.");

        if (!confirmed) return;

        try
        {
            File.Delete(filePath);
            RefreshLanguageList();
            _downloadStatusText.Text = $"Deleted model: {selectedLang}";
        }
        catch (Exception ex)
        {
            await ShowSimpleMessage($"Failed to delete: {ex.Message}");
        }
    }

    private void RefreshLanguageList()
    {
        var languages = GetAvailableLanguages();
        var currentSelection = _langComboBox.SelectedItem?.ToString();

        _langComboBox.ItemsSource = languages;

        if (currentSelection != null && languages.Contains(currentSelection))
            _langComboBox.SelectedItem = currentSelection;
        else
            _langComboBox.SelectedItem = languages.FirstOrDefault() ?? "eng";
    }

    private async Task ShowSimpleMessage(string message)
    {
        var dialog = new Window
        {
            Title = "Info",
            Width = 320,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Background = BgPanel
        };

        var okBtn = CreateButton("OK", Accent, AccentHover);
        okBtn.Width = 80;
        okBtn.HorizontalAlignment = HorizontalAlignment.Right;
        okBtn.Click += (_, _) => dialog.Close();

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = FgPrimary,
                    FontSize = 13
                },
                okBtn
            }
        };

        await dialog.ShowDialog(this);
    }

    private async Task<bool> ShowConfirmDialog(string title, string message)
    {
        var tcs = new TaskCompletionSource<bool>();
        var dialog = new Window
        {
            Title = title,
            Width = 380,
            Height = 190,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Background = BgPanel
        };

        var yesBtn = CreateButton("Yes", Danger, DangerHover);
        yesBtn.Width = 80;
        yesBtn.Click += (_, _) => { tcs.TrySetResult(true); dialog.Close(); };

        var noBtn = CreateButton("No", BgInput, BorderSoft);
        noBtn.Width = 80;
        noBtn.Click += (_, _) => { tcs.TrySetResult(false); dialog.Close(); };

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = FgPrimary,
                    FontSize = 13
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { noBtn, yesBtn }
                }
            }
        };

        await dialog.ShowDialog(this);
        return await tcs.Task;
    }

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB" };
        int i = 0;
        double d = bytes;
        while (d >= 1024 && i < suffixes.Length - 1) { d /= 1024; i++; }
        return $"{d:0.0} {suffixes[i]}";
    }

    private void OnSaveClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ResultSettings.Language = _langComboBox.SelectedItem?.ToString() ?? "eng";
        ResultSettings.ShortcutKey = _shortcutComboBox.SelectedItem?.ToString() ?? "F9";
        IsSaved = true;
        Close();
    }

    private string[] GetAvailableLanguages()
    {
        if (!Directory.Exists(_modelsDir))
            return new[] { "eng" };

        var langs = Directory.GetFiles(_modelsDir, "*.traineddata")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return langs.Length > 0 ? langs : new[] { "eng" };
    }
}