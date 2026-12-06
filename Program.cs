
using Avalonia;
using Avalonia.Fonts.Inter;

namespace ParkFlex;

// Avalonia masaüstü uygulamasının başlangıç noktası ve platform yapılandırmasıdır.
internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
