using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using ParkFlex.Models;
using ParkFlex.Views;
using ParkFlex.Views.Pages;

namespace ParkFlex.Views.Windows;

public sealed class MainWindow : Window
{
    private readonly User _user;
    private readonly ContentControl _pageHost = new();
    private readonly TextBlock _userInfoText = new();

    public MainWindow(User user)
    {
        _user = user;
        Title = "ParkFlex | Otopark Yönetimi";
        Width = 1280;
        Height = 800;
        MinWidth = 1000;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("235,*") };
        var sidebar = new DockPanel
        {
            Background = Ui.Brush("#101010"),
            Margin = new Thickness(0),
            LastChildFill = true
        };
        var logout = NavButton("Oturumu Kapat", "#333333");
        logout.Click += (_, _) => Logout();
        DockPanel.SetDock(logout, Dock.Bottom);
        sidebar.Children.Add(logout);

        var menu = new StackPanel { Margin = new Thickness(18), Spacing = 6 };
        menu.Children.Add(new TextBlock
        {
            Text = "PARKFLEX",
            Foreground = Ui.Brush("#E50914"),
            FontSize = 24,
            FontWeight = Avalonia.Media.FontWeight.Bold,
            Margin = new Thickness(8, 8, 8, 4)
        });
        _userInfoText.Text =
            $"{user.Username}  •  {(user.IsAdmin ? "Yönetici" : "Gişe Operatörü")}\n" +
            (App.IsDatabaseAvailable
                ? "MySQL bağlantısı aktif"
                : $"VERİTABANI BAĞLI DEĞİL: {App.DatabaseError ?? "MySQL bağlantı ayarlarını kontrol edin."}");
        _userInfoText.Foreground = Ui.Brush(App.IsDatabaseAvailable ? "#A3A3A3" : "#FFA500");
        _userInfoText.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _userInfoText.Margin = new Thickness(8, 0, 8, 22);
        menu.Children.Add(_userInfoText);

        AddNav(menu, "Park Haritası", () => ShowOverviewPage());
        AddNav(menu, "Araç Girişi", () => ShowVehicleEntryPage());
        AddNav(menu, "Araç Çıkışı / Tahsilat", () => ShowExitPage());
        // Abone listesini içerik alanında açar; diğer menü sayfalarıyla aynı navigasyon düzenini kullanır.
        AddNav(menu, "Aboneler", () => ShowPage(new SubscribersPage()));
        AddNav(menu, "Park Geçmişi", () => ShowPage(new VehicleHistoryPage()));
        if (user.IsAdmin)
        {
            AddNav(menu, "Ciro Raporu", () => ShowPage(new ReportsPage()));
        }

        sidebar.Children.Add(menu);
        root.Children.Add(sidebar);

        var contentBorder = new Border { Background = Ui.Brush("#141414"), Child = _pageHost };
        Grid.SetColumn(contentBorder, 1);
        root.Children.Add(contentBorder);
        Content = root;
        ShowOverviewPage();
    }

    private static Button NavButton(string label, string background) => new()
    {
        Content = label,
        HorizontalContentAlignment = HorizontalAlignment.Left,
        Background = Ui.Brush(background),
        MinHeight = 40
    };

    private static void AddNav(Panel menu, string label, Action action)
    {
        var button = NavButton(label, "#262626");
        button.Click += (_, _) => action();
        menu.Children.Add(button);
    }

    private void ShowPage(Control page) => _pageHost.Content = page;

    private void ShowOverviewPage(string? notice = null)
    {
        // Yeni sayfa örneği canlı park verilerini tekrar yükler ve giriş sonucunu isteğe bağlı gösterir.
        var page = new ParkOverviewPage(notice);
        // Haritadaki boş yer girişi, dolu yer ise ilgili aracın çıkış/tahsilat ekranını açar.
        page.EmptySlotSelected += slotCode => ShowVehicleEntryPage(slotCode);
        page.OccupiedSlotExitSelected += plate => ShowExitPage(plate);
        ShowPage(page);
    }

    private void ShowVehicleEntryPage(string? slotCode = null)
    {
        // Başarılı giriş olayı, kullanıcıyı yenilenmiş park haritasına geri taşır.
        var page = new VehicleEntryPage(slotCode);
        page.EntryCompleted += ShowOverviewPage;
        ShowPage(page);
    }

    private void ShowExitPage(string? plate = null)
    {
        var page = new VehicleExitPage(plate);
        // Tahsilat tamamlanınca kullanıcıyı işlem yapılan plakanın geçmişine götürür.
        page.ExitCompleted += completedPlate => ShowPage(new VehicleHistoryPage(completedPlate));
        ShowPage(page);
    }

    private void Logout()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var loginWindow = new LoginWindow();
            desktop.MainWindow = loginWindow;
            loginWindow.Show();
            Close();
        }
    }
}
