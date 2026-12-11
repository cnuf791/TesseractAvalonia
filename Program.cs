using Avalonia;

namespace TesseractAvalonia;

internal static class Program
{
    public static string[] Args = Array.Empty<string>();
    public static bool NeedsInitialSetup { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        Args = args;
        NeedsInitialSetup = CheckIfSetupNeeded();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static bool CheckIfSetupNeeded()
    {
        string modelsDir = Path.Combine(AppContext.BaseDirectory, "TrainedModels");
        if (!Directory.Exists(modelsDir))
            return true;

        var models = Directory.GetFiles(modelsDir, "*.traineddata");
        return models.Length == 0;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}