using System.Data;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MySql.Data.MySqlClient;
using ParkFlex.Services;

namespace ParkFlex.Views.Pages;

// Park yerlerinin boş/dolu durumunu harita biçiminde gösterir ve seçimleri yönlendirir.
public sealed class ParkOverviewPage : UserControl
{
    private readonly ParkService _parkService = new();
    private readonly WrapPanel _slotsPanel = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _summaryText = new();
    private readonly TextBlock _noticeText = new()
    {
        Foreground = Ui.Brush("#90EE90"),
        TextWrapping = TextWrapping.Wrap
    };
    private readonly TextBlock _errorText = new() { Foreground = Ui.Brush("#FF7777"), TextWrapping = TextWrapping.Wrap };
    private readonly Border _detailsCard = new()
    {
        Background = Ui.Brush("#1F1F1F"),
        CornerRadius = new Avalonia.CornerRadius(8),
        Padding = new Avalonia.Thickness(18),
        IsVisible = false
    };

    public event Action<string>? EmptySlotSelected;
    public event Action<string>? OccupiedSlotExitSelected;

    public ParkOverviewPage(string? notice = null)
    {
        // Girişten sonra iletilen sonucu harita yenilenirken başlığın altında görünür tutar.
        _noticeText.Text = notice ?? string.Empty;
        var refresh = new Button { Content = "Yenile", HorizontalAlignment = HorizontalAlignment.Right };
        refresh.Click += (_, _) => LoadSlots();
        var header = new DockPanel { Margin = new Avalonia.Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);
        var titleArea = new StackPanel();
        titleArea.Children.Add(Ui.Title("Canlı Park Haritası"));
        _summaryText.Foreground = Ui.Brush("#A3A3A3");
        _summaryText.Margin = new Avalonia.Thickness(0, -14, 0, 12);
        titleArea.Children.Add(_summaryText);
        titleArea.Children.Add(_noticeText);
        header.Children.Add(titleArea);

        var slotCard = Ui.Card(_slotsPanel);
        slotCard.Padding = new Avalonia.Thickness(22);
        var legend = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Margin = new Avalonia.Thickness(0, 12) };
        legend.Children.Add(new TextBlock { Text = "● Boş", Foreground = Ui.Brush("#2E9D62") });
        legend.Children.Add(new TextBlock { Text = "● Dolu", Foreground = Ui.Brush("#E50914") });

        var content = new StackPanel();
        content.Children.Add(header);
        content.Children.Add(slotCard);
        content.Children.Add(legend);
        content.Children.Add(_detailsCard);
        content.Children.Add(_errorText);
        Content = new ScrollViewer { Content = content, Margin = new Avalonia.Thickness(34) };
        LoadSlots();
    }

    private void LoadSlots()
    {
        try
        {
            // Her park yeri için durum rengi ve tıklama davranışı olan bir kutu oluşturur.
            DataTable slots = _parkService.GetSlots();
            _slotsPanel.Children.Clear();
            var occupied = 0;
            foreach (DataRow row in slots.Rows)
            {
                var isOccupied = Convert.ToBoolean(row["IsOccupied"]);
                var slotCode = Convert.ToString(row["SlotCode"]) ?? string.Empty;
                if (isOccupied) occupied++;
                var tile = new Button
                {
                    Width = 112,
                    MinHeight = 82,
                    Margin = new Avalonia.Thickness(8),
                    Background = Ui.Brush(isOccupied ? "#B83232" : "#2E9D62"),
                    Content = new TextBlock
                    {
                        Text = $"{slotCode}\n{(isOccupied ? "DOLU • Bilgi" : "BOŞ • Araç ekle")}",
                        FontSize = 16,
                        FontWeight = FontWeight.SemiBold,
                        TextAlignment = TextAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                };
                tile.Click += (_, _) => SelectSlot(slotCode, isOccupied);
                _slotsPanel.Children.Add(tile);
            }

            _summaryText.Text = $"Toplam {slots.Rows.Count} park yeri  •  {occupied} dolu  •  {slots.Rows.Count - occupied} boş";
            _errorText.Text = slots.Rows.Count == 0
                ? "Henüz park yeri verisi yok. Veritabanı bağlantısını kontrol edin."
                : string.Empty;
        }
        catch (MySqlException exception)
        {
            ShowError(exception);
        }
        catch (InvalidOperationException exception)
        {
            ShowError(exception);
        }
    }

    private void SelectSlot(string slotCode, bool isOccupied)
    {
        // Boş yer girişe, dolu yer ise aktif araç bilgilerinin ve çıkış seçeneğinin gösterimine gider.
        if (!isOccupied)
        {
            _detailsCard.IsVisible = false;
            EmptySlotSelected?.Invoke(slotCode);
            return;
        }

        try
        {
            var record = _parkService.FindActiveRecordBySlot(slotCode);
            if (record is null)
            {
                _detailsCard.Child = new TextBlock
                {
                    Text = $"{slotCode} dolu görünüyor ancak aktif araç kaydı bulunamadı. Haritayı yenileyin.",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                };
            }
            else
            {
                var details = new StackPanel { Spacing = 7 };
                details.Children.Add(new TextBlock
                {
                    Text = $"{record.SlotCode} • {record.Plate}",
                    FontSize = 20,
                    FontWeight = FontWeight.SemiBold
                });
                details.Children.Add(new TextBlock { Text = $"Müşteri: {ValueOrDash(record.CustomerName)}" });
                details.Children.Add(new TextBlock { Text = $"Telefon: {ValueOrDash(record.Phone)}" });
                details.Children.Add(new TextBlock { Text = $"Araç: {VehicleDescription(record)}" });
                details.Children.Add(new TextBlock { Text = $"Giriş: {record.EntryTime:dd.MM.yyyy HH:mm}" });
                details.Children.Add(new TextBlock { Text = $"Abone: {(record.IsSubscriber ? "Evet" : "Hayır")}" });
                details.Children.Add(new TextBlock
                {
                    Text = $"Ek hizmetler: {(record.HasWash ? "Yıkama" : string.Empty)}" +
                           $"{(record.HasWash && record.HasValet ? ", " : string.Empty)}" +
                           $"{(record.HasValet ? "Vale" : string.Empty)}" +
                           $"{(!record.HasWash && !record.HasValet ? "Yok" : string.Empty)}"
                });

                var exitButton = new Button
                {
                    Content = $"ÇIKIŞ EKRANINA GİT • {record.Plate}",
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Avalonia.Thickness(0, 10, 0, 0)
                };
                exitButton.Click += (_, _) => OccupiedSlotExitSelected?.Invoke(record.Plate);
                details.Children.Add(exitButton);
                _detailsCard.Child = details;
            }

            _detailsCard.IsVisible = true;
            _errorText.Text = string.Empty;
        }
        catch (MySqlException exception)
        {
            ShowError(exception);
        }
        catch (InvalidOperationException exception)
        {
            ShowError(exception);
        }
    }

    private static string ValueOrDash(string value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value;

    private static string VehicleDescription(ParkFlex.Models.ParkRecord record)
    {
        var vehicle = string.Join(" ", new[] { record.BrandModel, record.Color }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.IsNullOrWhiteSpace(vehicle) ? "-" : vehicle;
    }

    private void ShowError(Exception exception)
    {
        _errorText.Text = $"Park yerleri yüklenemedi: {exception.Message}";
        _summaryText.Text = "Veritabanı bağlantısı kullanılamıyor.";
    }
}
