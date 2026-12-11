using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using TesseractAvalonia.Models;
using TesseractAvalonia.Views;

namespace TesseractAvalonia;

public partial class App : Application
{
    public static TrayIcon? TrayIcon { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var imagePath = Program.Args.Length > 0 ? Program.Args[0] : string.Empty;
            var mainWindow = new OcrWindow(imagePath);
            desktop.MainWindow = mainWindow;

            TrayIcon = new TrayIcon
            {
                Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://TesseractAvalonia/Assets/ico.png"))),
                ToolTipText = "Tesseract OCR Overlay",
                IsVisible = true,
                Menu = new NativeMenu
                {
                    Items =
                    {
                        new NativeMenuItem("Open")
                        {
                            Command = new SimpleCommand(() =>
                            {
                                mainWindow.Show();
                                mainWindow.WindowState = WindowState.Normal;
                                mainWindow.Activate();
                            })
                        },
                        new NativeMenuItem("Exit")
                        {
                            Command = new SimpleCommand(() =>
                            {
                                TrayIcon?.Dispose();
                                desktop.Shutdown();
                            })
                        }
                    }
                }
            };

            TrayIcon.Clicked += (_, _) =>
            {
                mainWindow.Show();
                mainWindow.WindowState = WindowState.Normal;
                mainWindow.Activate();
            };

            mainWindow.Closing += (_, e) =>
            {
                e.Cancel = true;
                mainWindow.Hide();
            };

            if (Program.NeedsInitialSetup)
            {
                Dispatcher.UIThread.Post(async () =>
                {
                    mainWindow.Show();
                    mainWindow.WindowState = WindowState.Normal;
                    mainWindow.Activate();

                    var settingsWindow = new SettingsWindow(new AppSettings());
                    await settingsWindow.ShowDialog(mainWindow);

                    if (settingsWindow.IsSaved)
                    {
                        mainWindow.ApplySettings(settingsWindow.ResultSettings);
                    }
                }, DispatcherPriority.Background);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}

public class SimpleCommand : System.Windows.Input.ICommand
{
    private readonly Action _action;
    public SimpleCommand(Action action) => _action = action;
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => _action();
}