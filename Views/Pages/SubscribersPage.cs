using Avalonia.Controls;
using Avalonia.Layout;
using MySql.Data.MySqlClient;
using System.Data;
using ParkFlex.Services;

namespace ParkFlex.Views.Pages;

// Abone araçlarını arama, yenileme ve durum bilgileriyle gösteren liste ekranı.
public sealed class SubscribersPage : UserControl
{
    private readonly CustomerService _customerService = new();
    private readonly TextBox _searchBox = Ui.Input("Ad, telefon, plaka veya abone no ile ara");
    private readonly DataGrid _subscribersGrid = new()
    {
        AutoGenerateColumns = false,
        IsReadOnly = true,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        MinHeight = 450,
        Height = 520,
        Background = Ui.Brush("#1F1F1F"),
        Foreground = Ui.Brush("#F5F5F1"),
        RowBackground = Ui.Brush("#1F1F1F")
    };
    private readonly TextBlock _countText = new()
    {
        Foreground = Ui.Brush("#A3A3A3"),
        Margin = new Avalonia.Thickness(0, 8, 0, 8)
    };
    private readonly TextBlock _errorText = new()
    {
        Foreground = Ui.Brush("#FF7777"),
        TextWrapping = Avalonia.Media.TextWrapping.Wrap
    };

    public SubscribersPage()
    {
        // Sütun yolları doğrudan CLR özelliklerine bağlanır; DataRowView dinamik bağlama kullanılmaz.
        AddColumn("Ad Soyad", nameof(SubscriberRow.FullName), 1.4);
        AddColumn("Telefon", nameof(SubscriberRow.Phone), 1);
        AddColumn("Plaka", nameof(SubscriberRow.Plate), 1);
        AddColumn("Abone No", nameof(SubscriberRow.SubscriptionCode), 1);
        AddColumn("Durum", nameof(SubscriberRow.Status), 0.8);

        var refresh = new Button { Content = "Yenile" };
        refresh.Click += (_, _) => LoadSubscribers();
        var searchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        _searchBox.Margin = new Avalonia.Thickness(0, 5, 12, 5);
        searchRow.Children.Add(_searchBox);
        Avalonia.Controls.Grid.SetColumn(refresh, 1);
        searchRow.Children.Add(refresh);

        var content = new StackPanel();
        content.Children.Add(Ui.Title("Aboneler"));
        content.Children.Add(searchRow);
        content.Children.Add(_countText);
        content.Children.Add(_subscribersGrid);
        content.Children.Add(_errorText);
        Content = new ScrollViewer { Content = content, Margin = new Avalonia.Thickness(34) };

        _searchBox.TextChanged += (_, _) => LoadSubscribers();
        LoadSubscribers();
    }

    // Görünen başlığı DTO'daki CLR özelliğine bağlayarak sütun tanımını tek yerde toplar.
    private void AddColumn(string heading, string property, double width)
    {
        _subscribersGrid.Columns.Add(new DataGridTextColumn
        {
            Header = heading,
            Binding = new Avalonia.Data.Binding(property),
            Width = new DataGridLength(width, DataGridLengthUnitType.Star)
        });
    }

    // Arama metnine göre servisten yenilenmiş satırları alır ve boş sonuç durumunu bildirir.
    private void LoadSubscribers()
    {
        try
        {
            var subscribers = _customerService.SearchSubscribers(_searchBox.Text ?? string.Empty);
            // DataTable satırlarını açık özellikli DTO'lara çevirerek Avalonia binding'ini kararlı tutar.
            _subscribersGrid.ItemsSource = subscribers.Rows
                .Cast<DataRow>()
                .Select(row => new SubscriberRow(
                    ReadValue(row, "FullName"),
                    ReadValue(row, "Phone"),
                    ReadValue(row, "Plate"),
                    ReadValue(row, "SubscriptionCode"),
                    ReadValue(row, "Status")))
                .ToArray();
            _countText.Text = $"Abone sayısı • {subscribers.Rows.Count:N0}";
            _errorText.Text = subscribers.Rows.Count == 0
                ? string.IsNullOrWhiteSpace(_searchBox.Text)
                    ? "Kayıtlı abone bulunamadı."
                    : "Aramanızla eşleşen abone bulunamadı."
                : string.Empty;
        }
        catch (MySqlException exception)
        {
            _errorText.Text = $"Abone listesi yüklenemedi: {exception.Message}";
        }
        catch (InvalidOperationException exception)
        {
            _errorText.Text = $"Abone listesi yüklenemedi: {exception.Message}";
        }
    }

    private static string ReadValue(DataRow row, string columnName)
    {
        // SQL NULL ve boş metinler boş hücre yerine okunabilir bir çizgiyle gösterilir.
        if (row.IsNull(columnName))
        {
            return "-";
        }

        var value = Convert.ToString(row[columnName]);
        return string.IsNullOrWhiteSpace(value) ? "-" : value;
    }

    // Grid'in bağlandığı sütun adlarını servis sorgusundaki alan adlarından bağımsız, açıkça tanımlar.
    public sealed record SubscriberRow(
        string FullName,
        string Phone,
        string Plate,
        string SubscriptionCode,
        string Status);
}
