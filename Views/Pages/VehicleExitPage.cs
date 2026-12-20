using Avalonia.Controls;
using Avalonia.Layout;
using MySql.Data.MySqlClient;
using ParkFlex.Models;
using ParkFlex.Services;
using ParkFlex.Validation;

namespace ParkFlex.Views.Pages;

// Plaka veya abone numarasıyla aktif kaydı bulur ve mevcut tahsilat akışını yürütür.
public sealed class VehicleExitPage : UserControl
{
    private readonly ParkService _parkService = new();
    private readonly TextBox _plate = Ui.Input();
    private readonly TextBox _subscriptionCode = Ui.Input("AB-1001");
    private readonly TextBlock _recordText = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Avalonia.Thickness(0, 8, 0, 16) };
    private readonly TextBlock _durationText = new();
    private readonly TextBlock _parkingFeeText = new();
    private readonly TextBlock _extrasText = new();
    private readonly TextBlock _totalText = new() { FontSize = 22, FontWeight = Avalonia.Media.FontWeight.Bold, Foreground = Ui.Brush("#E50914") };
    private readonly TextBlock _status = Ui.Message();
    private readonly Button _checkoutButton = new() { Content = "TAHSİL ET VE ÇIKIŞI TAMAMLA", IsEnabled = false };
    private ParkRecord? _currentRecord;

    public event Action<string>? ExitCompleted;

    public VehicleExitPage(string? initialPlate = null)
    {
        var search = new Button { Content = "SORGULA" };
        search.Click += (_, _) => Search();
        var searchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        searchRow.Children.Add(_plate);
        Avalonia.Controls.Grid.SetColumn(search, 1);
        searchRow.Children.Add(search);

        var searchBySubscription = new Button { Content = "ABONE NO İLE SORGULA" };
        searchBySubscription.Click += (_, _) => SearchBySubscription();
        var subscriptionRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        subscriptionRow.Children.Add(_subscriptionCode);
        Avalonia.Controls.Grid.SetColumn(searchBySubscription, 1);
        subscriptionRow.Children.Add(searchBySubscription);

        var quote = new StackPanel { Spacing = 8 };
        quote.Children.Add(new TextBlock { Text = "TAHSİLAT ÖZETİ", FontWeight = Avalonia.Media.FontWeight.Bold, Margin = new Avalonia.Thickness(0, 0, 0, 5) });
        quote.Children.Add(_durationText);
        quote.Children.Add(_parkingFeeText);
        quote.Children.Add(_extrasText);
        quote.Children.Add(_totalText);
        var quoteBorder = new Border
        {
            Background = Ui.Brush("#262626"),
            CornerRadius = new Avalonia.CornerRadius(6),
            Padding = new Avalonia.Thickness(18),
            Child = quote
        };
        _checkoutButton.HorizontalAlignment = HorizontalAlignment.Left;
        _checkoutButton.Margin = new Avalonia.Thickness(0, 15, 0, 0);
        _checkoutButton.Click += (_, _) => Checkout();
        var form = new StackPanel();
        form.Children.Add(Ui.Label("Plaka sorgula"));
        form.Children.Add(searchRow);
        form.Children.Add(Ui.Label("Abone No ile Sorgula"));
        form.Children.Add(subscriptionRow);
        form.Children.Add(_recordText);
        form.Children.Add(quoteBorder);
        form.Children.Add(_checkoutButton);
        form.Children.Add(_status);
        var card = Ui.Card(form);
        card.MaxWidth = 900;
        card.HorizontalAlignment = HorizontalAlignment.Left;
        Content = Ui.Page("Araç Çıkışı ve Tahsilat", card);

        if (!string.IsNullOrWhiteSpace(initialPlate))
        {
            _plate.Text = initialPlate.Trim().ToUpperInvariant();
            Search();
        }
    }

    private void Search()
    {
        try
        {
            // Yalnızca aktif kaydı bulur ve tahsilat öncesi ücret özetini gösterir.
            var record = _parkService.FindActiveRecord(_plate.Text ?? string.Empty);
            if (record is null)
            {
                ClearCurrentRecord("Aktif park kaydı bulunamadı.");
                return;
            }

            ShowRecord(record);
        }
        catch (MySqlException exception)
        {
            ClearCurrentRecord("Aktif park kaydı sorgulanamadı.");
            SetError($"Veritabanı sorgusu başarısız: {exception.Message}");
        }
        catch (InvalidOperationException exception)
        {
            ClearCurrentRecord("Aktif park kaydı sorgulanamadı.");
            SetError(exception.Message);
        }
    }

    private void SearchBySubscription()
    {
        // Biçim doğru olsa bile yalnızca içeride aktif park kaydı bulunursa ödeme açılır.
        var code = ParkFlexValidator.NormalizeSubscriptionCode(_subscriptionCode.Text);
        if (!ParkFlexValidator.IsSubscriptionCodeValid(code))
        {
            ClearCurrentRecord("Abone numarası biçimi geçersiz.");
            SetError("Geçerli bir abone numarası girin (AB-1001 veya PF-XXXXXXXX).");
            return;
        }

        try
        {
            var record = _parkService.FindActiveRecordBySubscriptionCode(code);
            if (record is null)
            {
                ClearCurrentRecord("Bu abone numarasına ait aktif park kaydı bulunamadı.");
                SetError("Abone kaydı bulunamadı veya araç şu anda otoparkta aktif değil.");
                return;
            }

            _plate.Text = record.Plate;
            ShowRecord(record, code);
        }
        catch (MySqlException exception)
        {
            ClearCurrentRecord("Abone numarası sorgulanamadı.");
            SetError($"Veritabanı sorgusu başarısız: {exception.Message}");
        }
        catch (InvalidOperationException exception)
        {
            ClearCurrentRecord("Abone numarası sorgulanamadı.");
            SetError(exception.Message);
        }
        catch (ArgumentException exception)
        {
            ClearCurrentRecord("Abone numarası biçimi geçersiz.");
            SetError(exception.Message);
        }
    }

    private void ShowRecord(ParkRecord record, string? lookupCode = null)
    {
        // Her iki sorgu türü aynı kayıt gösterimini ve ücret hesaplamasını paylaşır.
        _currentRecord = record;
        _checkoutButton.IsEnabled = true;
        var now = DateTime.Now;
        var duration = now - record.EntryTime;
        var billedHours = Math.Max(1, (int)Math.Ceiling(Math.Max(0, duration.TotalMinutes) / 60d));
        var parkingFee = billedHours * ParkService.HourlyRate;
        var extraFee = (record.HasWash ? ParkService.WashFee : 0m) +
                       (record.HasValet ? ParkService.ValetFee : 0m);
        var total = _parkService.CalculateFee(record, now);
        var code = string.IsNullOrWhiteSpace(record.SubscriptionCode)
            ? lookupCode ?? "-"
            : record.SubscriptionCode;
        _recordText.Text =
            $"Müşteri: {record.CustomerName}  •  Telefon: {record.Phone}\n" +
            $"Plaka: {record.Plate}  •  Abone No: {code}  •  Park yeri: {record.SlotCode}\n" +
            $"Giriş: {record.EntryTime:dd.MM.yyyy HH:mm}  •  Abone durumu: {(record.IsSubscriber ? "Aktif" : "Hayır")}";
        _durationText.Text = $"Süre: {FormatDuration(duration)}  •  Ücretlendirilen süre: {billedHours} saat";
        _parkingFeeText.Text = $"Park ücreti: {parkingFee:C2}";
        _extrasText.Text =
            $"Ek hizmetler: {(record.HasWash ? "Yıkama ₺200 " : string.Empty)}" +
            $"{(record.HasValet ? "Vale ₺100" : string.Empty)}" +
            $"{(!record.HasWash && !record.HasValet ? "Yok" : string.Empty)}  (Toplam {extraFee:C2})";
        _totalText.Text = $"TOPLAM: {total:C2}";
        _status.Text = string.Empty;
    }

    private void Checkout()
    {
        // Tahsilatın asıl güncellemesi servis transaction'ında yapılır; başarılıysa mevcut navigasyon tetiklenir.
        if (_currentRecord is null) return;
        try
        {
            // Servis çıkış saatini, ücreti ve park yerinin boşalmasını birlikte kaydeder.
            var total = _parkService.CompleteExit(_currentRecord.Plate);
            _status.Text = $"Tahsilat tamamlandı. Tahsil edilen tutar: {total:C2}";
            _status.Foreground = Ui.Brush("#90EE90");
            _currentRecord = null;
            _checkoutButton.IsEnabled = false;
            _recordText.Text =
                $"Çıkış kaydı tamamlandı.\nPlaka: {_plate.Text?.Trim().ToUpperInvariant()}\n" +
                $"Çıkış zamanı: {DateTime.Now:dd.MM.yyyy HH:mm}\nTahsilat: {total:C2}";
            _durationText.Text = string.Empty;
            _parkingFeeText.Text = string.Empty;
            _extrasText.Text = string.Empty;
            _totalText.Text = string.Empty;
            // Ana pencere bu olayı dinleyerek ilgili plakayla geçmiş ekranını açar.
            ExitCompleted?.Invoke(_plate.Text?.Trim().ToUpperInvariant() ?? string.Empty);
        }
        catch (MySqlException exception)
        {
            SetError($"Tahsilat veritabanına kaydedilemedi: {exception.Message}");
        }
        catch (InvalidOperationException exception)
        {
            SetError(exception.Message);
        }
    }

    private void ClearQuote()
    {
        _durationText.Text = string.Empty;
        _parkingFeeText.Text = string.Empty;
        _extrasText.Text = string.Empty;
        _totalText.Text = string.Empty;
    }

    private void ClearCurrentRecord(string message)
    {
        // Eski arama sonucu üzerinden yanlışlıkla ödeme yapılmasını önlemek için seçimi de sıfırlar.
        _currentRecord = null;
        _checkoutButton.IsEnabled = false;
        _recordText.Text = message;
        _status.Text = string.Empty;
        ClearQuote();
    }

    private void SetError(string message)
    {
        _status.Text = message;
        _status.Foreground = Ui.Brush("#FF4500");
    }

    private static string FormatDuration(TimeSpan duration)
    {
        var totalMinutes = Math.Max(0, (int)duration.TotalMinutes);
        return $"{totalMinutes / 60} saat {totalMinutes % 60} dakika";
    }
}
