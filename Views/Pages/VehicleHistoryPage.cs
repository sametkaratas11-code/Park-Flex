using Avalonia.Controls;
using System.Data;
using System.Globalization;
using MySql.Data.MySqlClient;
using ParkFlex.Models;
using ParkFlex.Services;

namespace ParkFlex.Views.Pages;

public sealed class VehicleHistoryPage : UserControl
{
    private readonly ParkService _parkService = new();
    private readonly TextBox _searchBox = Ui.Input("Plaka, telefon veya park yeri ile ara");
    private readonly DataGrid _historyGrid = new()
    {
        AutoGenerateColumns = false,
        IsReadOnly = true,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        MinHeight = 450,
        Height = 520,
        MinWidth = 1450,
        Background = Ui.Brush("#1F1F1F"),
        Foreground = Ui.Brush("#F5F5F1"),
        RowBackground = Ui.Brush("#1F1F1F")
    };
    private readonly TextBlock _errorText = new() { Foreground = Ui.Brush("#FF7777"), TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _countText = new() { Foreground = Ui.Brush("#A3A3A3"), Margin = new Avalonia.Thickness(0, 8, 0, 8) };

    public VehicleHistoryPage(string? initialSearch = null)
    {
        AddColumn("Plaka", nameof(ParkHistoryRow.Plate), 105);
        AddColumn("Müşteri", nameof(ParkHistoryRow.Customer), 155);
        AddColumn("Telefon", nameof(ParkHistoryRow.Phone), 120);
        AddColumn("Araç / Renk", nameof(ParkHistoryRow.Vehicle), 175);
        AddColumn("Park Yeri", nameof(ParkHistoryRow.Slot), 85);
        AddColumn("Giriş Zamanı", nameof(ParkHistoryRow.EntryTime), 145);
        AddColumn("Çıkış Zamanı", nameof(ParkHistoryRow.ExitTime), 145);
        AddColumn("Park Süresi", nameof(ParkHistoryRow.Duration), 115);
        AddColumn("Abone", nameof(ParkHistoryRow.Subscriber), 70);
        AddColumn("Yıkama", nameof(ParkHistoryRow.Wash), 75);
        AddColumn("Vale", nameof(ParkHistoryRow.Valet), 65);
        AddColumn("Tahsilat", nameof(ParkHistoryRow.Fee), 110);
        AddColumn("Durum", nameof(ParkHistoryRow.Status), 105);

        var searchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        _searchBox.Margin = new Avalonia.Thickness(0, 5, 12, 5);
        _searchBox.Text = initialSearch;
        searchRow.Children.Add(_searchBox);
        var refresh = new Button { Content = "Yenile" };
        refresh.Click += (_, _) => LoadHistory();
        Avalonia.Controls.Grid.SetColumn(refresh, 1);
        searchRow.Children.Add(refresh);

        var content = new StackPanel();
        content.Children.Add(Ui.Title("Park Geçmişi"));
        content.Children.Add(searchRow);
        content.Children.Add(_countText);
        content.Children.Add(_historyGrid);
        content.Children.Add(_errorText);
        Content = new ScrollViewer { Content = content, Margin = new Avalonia.Thickness(34) };

        _searchBox.TextChanged += (_, _) => LoadHistory();
        LoadHistory();
    }

    private void LoadHistory()
    {
        try
        {
            var source = _parkService.GetHistory(_searchBox.Text ?? string.Empty);
            var rows = CreateDisplayRows(source);
            _historyGrid.ItemsSource = rows;
            _countText.Text = string.IsNullOrWhiteSpace(_searchBox.Text)
                ? $"Tüm park kayıtları • {rows.Count:N0} kayıt"
                : $"Arama sonucu • {rows.Count:N0} kayıt";
            _errorText.Text = rows.Count == 0
                ? string.IsNullOrWhiteSpace(_searchBox.Text)
                    ? "Veritabanında park kaydı bulunamadı. MySQL bağlantısını kontrol edin veya örnek veri kurulumu tamamlanmamış olabilir."
                    : "Aramanızla eşleşen kayıt bulunamadı."
                : string.Empty;
        }
        catch (MySqlException exception)
        {
            _errorText.Text = $"Park geçmişi yüklenemedi: {exception.Message}";
        }
        catch (InvalidOperationException exception)
        {
            _errorText.Text = $"Park geçmişi yüklenemedi: {exception.Message}";
        }
    }

    private void AddColumn(string header, string propertyName, double width)
    {
        _historyGrid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new Avalonia.Data.Binding(propertyName),
            Width = new DataGridLength(width)
        });
    }

    private static List<ParkHistoryRow> CreateDisplayRows(DataTable source)
    {
        var display = new List<ParkHistoryRow>(source.Rows.Count);
        var turkishCulture = CultureInfo.GetCultureInfo("tr-TR");
        foreach (DataRow row in source.Rows)
        {
            var isActive = Convert.ToBoolean(row["IsActive"]);
            var exitTime = row["ExitTime"] == DBNull.Value
                ? "Devam ediyor"
                : Convert.ToDateTime(row["ExitTime"]).ToString("dd.MM.yyyy HH:mm", turkishCulture);
            var vehicleDescription = string.Join(" / ", new[]
                {
                    row["BrandModel"] == DBNull.Value ? string.Empty : Convert.ToString(row["BrandModel"]) ?? string.Empty,
                    row["Color"] == DBNull.Value ? string.Empty : Convert.ToString(row["Color"]) ?? string.Empty
                }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
            var duration = row["ExitTime"] == DBNull.Value
                ? "Devam ediyor"
                : FormatDuration(Convert.ToDateTime(row["ExitTime"]) - Convert.ToDateTime(row["EntryTime"]));
            var fee = isActive
                ? "Henüz hesaplanmadı"
                : Convert.ToDecimal(row["TotalFee"]).ToString("C2", turkishCulture);

            display.Add(new ParkHistoryRow
            {
                Plate = Convert.ToString(row["Plate"]) ?? "-",
                Customer = row["CustomerName"] == DBNull.Value ? "-" : Convert.ToString(row["CustomerName"]) ?? "-",
                Phone = Convert.ToString(row["Phone"]) ?? "-",
                Vehicle = string.IsNullOrWhiteSpace(vehicleDescription) ? "-" : vehicleDescription,
                Slot = Convert.ToString(row["SlotCode"]) ?? "-",
                EntryTime = Convert.ToDateTime(row["EntryTime"]).ToString("dd.MM.yyyy HH:mm", turkishCulture),
                ExitTime = exitTime,
                Duration = duration,
                Subscriber = YesNo(row["IsSubscriber"]),
                Wash = YesNo(row["HasWash"]),
                Valet = YesNo(row["HasValet"]),
                Fee = fee,
                Status = isActive ? "Aktif" : "Tamamlandı"
            });
        }

        return display;
    }

    private static string YesNo(object value) =>
        Convert.ToBoolean(value) ? "Evet" : "Hayır";

    private static string FormatDuration(TimeSpan duration)
    {
        var totalMinutes = Math.Max(0, (int)duration.TotalMinutes);
        return $"{totalMinutes / 60} sa {totalMinutes % 60} dk";
    }
}
