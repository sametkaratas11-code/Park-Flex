using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using ParkFlex.Models;
using ParkFlex.Services;
using ParkFlex.Views;

namespace ParkFlex.Views.Windows;

// Kullanıcı girişini alır ve doğrulama başarılı olduğunda ana pencereye geçer.
public sealed class LoginWindow : Window
{
    private readonly AuthService _authService = new();
    private readonly TextBox _usernameBox = Ui.Input();
    private readonly TextBox _passwordBox = new() { PasswordChar = '●', MinHeight = 38 };
    private readonly TextBlock _statusText = Ui.Message();

    public LoginWindow()
    {
        Title = "ParkFlex | Yetkili Girişi";
        Width = 900;
        Height = 560;
        MinWidth = 760;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _usernameBox.Text = "admin";
        _passwordBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Login();
            }
        };

        var layout = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1.15*,0.85*")
        };
        var brandPanel = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(54),
            Spacing = 10
        };
        brandPanel.Children.Add(new TextBlock
        {
            Text = "PARKFLEX",
            FontSize = 38,
            FontWeight = Avalonia.Media.FontWeight.Bold,
            Foreground = Brushes.White
        });
        brandPanel.Children.Add(new TextBlock
        {
            Text = "Akıllı Otopark ve Gişe Otomasyonu",
            FontSize = 18,
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.Wrap
        });
        brandPanel.Children.Add(new TextBlock
        {
            Text = "Güvenli, hızlı ve düzenli otopark yönetimi.",
            Foreground = Ui.Brush("#F5C7C9")
        });
        layout.Children.Add(new Border
        {
            Background = Ui.Brush("#E50914"),
            Child = brandPanel
        });

        var form = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(42),
            Spacing = 5
        };
        form.Children.Add(new TextBlock { Text = "Yetkili Girişi", FontSize = 28, FontWeight = Avalonia.Media.FontWeight.SemiBold });
        form.Children.Add(new TextBlock
        {
            Text = "Devam etmek için hesabınızla giriş yapın.",
            Foreground = Ui.Brush("#A3A3A3"),
            Margin = new Thickness(0, 0, 0, 18)
        });
        form.Children.Add(Ui.Label("Kullanıcı adı"));
        form.Children.Add(_usernameBox);
        form.Children.Add(Ui.Label("Parola"));
        form.Children.Add(_passwordBox);
        var loginButton = new Button { Content = "GİRİŞ YAP", MinHeight = 42, Margin = new Thickness(0, 8, 0, 5) };
        loginButton.Click += (_, _) => Login();
        form.Children.Add(loginButton);
        form.Children.Add(_statusText);
        form.Children.Add(new TextBlock
        {
            Text = "Demo hesapları: admin / 123  •  gise / 123",
            Foreground = Ui.Brush("#A3A3A3"),
            FontSize = 12,
            Margin = new Thickness(0, 14, 0, 0)
        });
        var formBorder = new Border { Background = Ui.Brush("#1F1F1F"), Child = form };
        Grid.SetColumn(formBorder, 1);
        layout.Children.Add(formBorder);
        Content = layout;
    }

    private void Login()
    {
        // Boş girişleri engeller, sonra kimlik doğrulamayı AuthService'e bırakır.
        var username = _usernameBox.Text?.Trim() ?? string.Empty;
        var password = _passwordBox.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            SetStatus("Kullanıcı adı ve parola girilmelidir.", "#FF7777");
            return;
        }

        if (!_authService.Login(username, password, out User? user, out var message))
        {
            SetStatus(message, "#FF7777");
            return;
        }

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = new MainWindow(user!);
            desktop.MainWindow = mainWindow;
            mainWindow.Show();
            Close();
        }

        if (!App.IsDatabaseAvailable)
        {
            SetStatus(message, "#FFA500");
        }
    }

    private void SetStatus(string text, string color)
    {
        _statusText.Text = text;
        _statusText.Foreground = Ui.Brush(color);
    }
}
