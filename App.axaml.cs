using System.Diagnostics;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ParkFlex.Data;
using ParkFlex.Views.Windows;

namespace ParkFlex;

// Uygulama başlarken veritabanını hazırlar ve giriş penceresini açar.
public partial class App : Application
{
    public static bool IsDatabaseAvailable { get; private set; }
    public static string? DatabaseError { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // Bağlantı başarısız olsa bile uygulama açılır; hata bilgisi arayüzde gösterilir.
        IsDatabaseAvailable = DbInitializer.Initialize();
        DatabaseError = DbInitializer.LastInitializationError;
        if (!IsDatabaseAvailable)
        {
            Debug.WriteLine("ParkFlex MySQL initialization failed. Offline demo login is available.");
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new LoginWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
