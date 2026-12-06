using Avalonia.Controls;
using Avalonia.Layout;
using System.Data;
using System.Globalization;
using MySql.Data.MySqlClient;
using ParkFlex.Services;

namespace ParkFlex.Views.Pages;

// Toplam ciro, işlem sayıları ve son 12 aylık raporu gösterir.
public sealed class ReportsPage : UserControl
{
    private readonly ParkService _parkService = new();
    private readonly TextBlock _revenueText = new() { Text = "₺0,00", FontSize = 32, FontWeight = Avalonia.Media.FontWeight.Bold, Foreground = Ui.Brush("#E50914") };
    private readonly TextBlock _countText = new() { Text = "0", FontSize = 32, FontWeight = Avalonia.Media.FontWeight.Bold };
    private readonly TextBlock _activeCountText = new() { Text = "0", FontSize = 32, FontWeight = Avalonia.Media.FontWeight.Bold, Foreground = Ui.Brush("#90EE90") };
    private readonly TextBlock _errorText = new() { Foreground = Ui.Brush("#FF7777"), TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly DataGrid _monthlyGrid = new()
    {
        AutoGenerateColumns = false,
        IsReadOnly = true,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        MinHeight = 300,
        Margin = new Avalonia.Thickness(0, 18, 0, 0)
    };

    public ReportsPage()
    {
        _monthlyGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Ay",
            Binding = new Avalonia.Data.Binding("Period"),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        _monthlyGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Tamamlanan işlem",
            Binding = new Avalonia.Data.Binding("Completed"),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        _monthlyGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Aylık ciro",
            Binding = new Avalonia.Data.Binding("Revenue"),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });

        var refresh = new Button { Content = "Raporu Yenile", HorizontalAlignment = HorizontalAlignment.Right };
        refresh.Click += (_, _) => LoadReport();
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var title = new StackPanel();
        title.Children.Add(Ui.Title("Ciro Raporu"));
        title.Children.Add(new TextBlock
        {
            Text = "DEMO VERİSİ • Son 12 aya yayılmış örnek işlem geçmişi",
            Foreground = Ui.Brush("#A3A3A3"),
            Margin = new Avalonia.Thickness(0, -14, 0, 16)
        });
        header.Children.Add(title);
        Avalonia.Controls.Grid.SetColumn(refresh, 1);
        header.Children.Add(refresh);

        var cards = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        cards.Children.Add(ReportCard("TOPLAM CİRO", _revenueText));
        cards.Children.Add(ReportCard("TAMAMLANAN İŞLEM", _countText));
        cards.Children.Add(ReportCard("ŞU AN PARKTA", _activeCountText));
        var content = new StackPanel();
        content.Children.Add(header);
        content.Children.Add(cards);
        content.Children.Add(new TextBlock
        {
            Text = "SON 12 AYIN CİRO VE İŞLEM GEÇMİŞİ",
            FontSize = 16,
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
            Margin = new Avalonia.Thickness(0, 24, 0, 8)
        });
        content.Children.Add(_monthlyGrid);
        content.Children.Add(_errorText);
        Content = new ScrollViewer { Content = content, Margin = new Avalonia.Thickness(34) };
        LoadReport();
    }

    private static Border ReportCard(string heading, TextBlock value)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = heading, Foreground = Ui.Brush("#A3A3A3"), FontSize = 13 });
        value.Margin = new Avalonia.Thickness(0, 12, 0, 0);
        stack.Children.Add(value);
        return new Border
        {
            Background = Ui.Brush("#1F1F1F"),
            CornerRadius = new Avalonia.CornerRadius(8),
            Padding = new Avalonia.Thickness(24),
            MinWidth = 270,
            Child = stack
        };
    }

    private void LoadReport()
    {
        try
        {
            // Özet kartlarını ve aylık tabloyu servislerden alınan güncel verilerle doldurur.
            var report = _parkService.GetReport();
            _revenueText.Text = report.Revenue.ToString("C2");
            _countText.Text = report.CompletedCount.ToString("N0");
            _activeCountText.Text = report.ActiveCount.ToString("N0");
            _monthlyGrid.ItemsSource = CreateMonthlyDisplay(_parkService.GetMonthlyReport()).DefaultView;
            _errorText.Text = string.Empty;
        }
        catch (MySqlException exception)
        {
            _errorText.Text = $"Rapor alınamadı: {exception.Message}";
        }
        catch (InvalidOperationException exception)
        {
            _errorText.Text = $"Rapor alınamadı: {exception.Message}";
        }
    }

    private static DataTable CreateMonthlyDisplay(DataTable source)
    {
        // Veritabanı yıl/ay değerlerini Türkçe tarih ve para biçimine dönüştürür.
        var display = new DataTable();
        display.Columns.Add("Period", typeof(string));
        display.Columns.Add("Completed", typeof(string));
        display.Columns.Add("Revenue", typeof(string));
        var culture = CultureInfo.GetCultureInfo("tr-TR");

        foreach (DataRow row in source.Rows)
        {
            var month = new DateTime(
                Convert.ToInt32(row["ReportYear"]),
                Convert.ToInt32(row["ReportMonth"]),
                1);
            display.Rows.Add(
                month.ToString("MMMM yyyy", culture),
                Convert.ToInt32(row["CompletedCount"]).ToString("N0", culture),
                Convert.ToDecimal(row["Revenue"]).ToString("C2", culture));
        }

        return display;
    }
}
