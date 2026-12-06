using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ParkFlex.Views;

// Sayfalarda ortak kullanılan başlık, alan, kart ve kaydırılabilir içerik bileşenlerini üretir.
internal static class Ui
{
    public static TextBlock Title(string text) => new()
    {
        Text = text,
        FontSize = 28,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 0, 0, 18)
    };

    public static TextBlock Label(string text) => new()
    {
        Text = text,
        Foreground = Brush("#A3A3A3"),
        FontSize = 13,
        Margin = new Thickness(0, 5, 0, 2)
    };

    public static TextBox Input(string watermark = "") => new()
    {
        Watermark = watermark,
        MinHeight = 38,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };

    public static TextBlock Message() => new()
    {
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 10, 0, 0)
    };

    public static Border Card(Control content) => new()
    {
        Background = Brush("#1F1F1F"),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(22),
        Child = content
    };

    public static ScrollViewer Page(string title, Control content, string? subtitle = null)
    {
        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(Title(title));
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            stack.Children.Add(new TextBlock
            {
                Text = subtitle,
                Foreground = Brush("#A3A3A3"),
                Margin = new Thickness(0, -12, 0, 12)
            });
        }
        stack.Children.Add(content);
        return new ScrollViewer
        {
            Content = stack,
            Margin = new Thickness(34),
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };
    }

    public static SolidColorBrush Brush(string color) =>
        new(Color.Parse(color));
}
