using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MySql.Data.MySqlClient;
using ParkFlex.Services;
using ParkFlex.Validation;

namespace ParkFlex.Views.Pages;

// Plaka veya doğrulanmış abone numarasıyla tek transaction içinde araç girişi açar.
public sealed class VehicleEntryPage : UserControl
{
    private readonly ParkService _parkService = new();
    private readonly TextBox _plate = Ui.Input();
    private readonly TextBox _name = Ui.Input();
    private readonly TextBox _phone = Ui.Input();
    private readonly TextBox _subscriptionCode = Ui.Input("Örn: AB-1001");
    private readonly TextBox _brandModel = Ui.Input();
    private readonly TextBox _color = Ui.Input();
    private readonly CheckBox _subscriber = new() { Content = "Abone araç" };
    private readonly CheckBox _wash = new() { Content = "Araç yıkama (+₺200)" };
    private readonly CheckBox _valet = new() { Content = "Vale hizmeti (+₺100)" };
    private readonly TextBlock _status = Ui.Message();
    private readonly CustomerService _customerService = new();
    private readonly Button _entryButton = new() { Content = "Göster" };
    private readonly Border _stageOne = CreateStageBadge("1. Bilgileri Göster");
    private readonly Border _stageTwo = CreateStageBadge("2. Girişi Kaydet");
    private readonly TextBlock _previewState = new()
    {
        Text = "Bekleme",
        FontWeight = Avalonia.Media.FontWeight.SemiBold,
        Foreground = Ui.Brush("#A3A3A3")
    };
    private readonly TextBlock _previewPlate = CreatePreviewValue("—");
    private readonly TextBlock _previewSubscription = CreatePreviewValue("Abone durumu: Bekleniyor");
    private readonly TextBlock _previewLastEntry = CreatePreviewValue("Son giriş: —");
    private readonly TextBlock _previewExtras = CreatePreviewValue("Ek hizmetler: Bekleniyor");
    private readonly TextBlock _previewEstimate = CreatePreviewValue("Tahmini ücret: —");
    // Kaydedilecek abone numarasının kullanıcı tarafından gerçekten sorgulandığını izler.
    private string? _verifiedSubscriptionCode;
    private bool _isReadyToSave;

    private readonly string? _selectedSlotCode;

    public event Action<string>? EntryCompleted;

    public VehicleEntryPage(string? selectedSlotCode = null)
    {
        _selectedSlotCode = selectedSlotCode;
        var form = new StackPanel { Spacing = 6 };
        form.Children.Add(CreateStageIndicator());
        if (!string.IsNullOrWhiteSpace(_selectedSlotCode))
        {
            form.Children.Add(new TextBlock
            {
                Text = $"Seçilen park yeri: {_selectedSlotCode}",
                FontSize = 16,
                FontWeight = Avalonia.Media.FontWeight.SemiBold,
                Foreground = Ui.Brush("#90EE90"),
                Margin = new Avalonia.Thickness(0, 0, 0, 12)
            });
        }
        AddField(form, "Araç plakası", _plate);
        AddField(form, "Abone No", _subscriptionCode);
        AddField(form, "Müşteri adı soyadı", _name);
        AddField(form, "Telefon", _phone);
        AddField(form, "Marka / model (isteğe bağlı)", _brandModel);
        AddField(form, "Renk (isteğe bağlı)", _color);
        form.Children.Add(_subscriber);
        form.Children.Add(_wash);
        form.Children.Add(_valet);
        _entryButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        _entryButton.Margin = new Avalonia.Thickness(0, 14, 0, 4);
        _entryButton.MinHeight = 52;
        _entryButton.Padding = new Avalonia.Thickness(18, 12);
        _entryButton.CornerRadius = new Avalonia.CornerRadius(8);
        _entryButton.FontSize = 16;
        _entryButton.FontWeight = Avalonia.Media.FontWeight.SemiBold;
        _entryButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        _entryButton.VerticalContentAlignment = VerticalAlignment.Center;
        _entryButton.Click += (_, _) => HandleEntryAction();
        form.Children.Add(_entryButton);
        form.Children.Add(_status);
        var formCard = Ui.Card(form);
        var previewCard = CreatePreviewCard();
        var layout = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("3*,2*")
        };
        layout.Children.Add(formCard);
        Avalonia.Controls.Grid.SetColumn(previewCard, 1);
        layout.Children.Add(previewCard);
        formCard.Margin = new Avalonia.Thickness(0, 0, 10, 0);
        previewCard.Margin = new Avalonia.Thickness(10, 0, 0, 0);
        Content = Ui.Page("Araç Girişi", layout);

        _plate.TextChanged += (_, _) => ResetEntryState();
        _subscriptionCode.TextChanged += (_, _) => ResetEntryState(clearVerifiedSubscription: true);
        _name.TextChanged += (_, _) => UpdatePreview();
        _phone.TextChanged += (_, _) => UpdatePreview();
        _brandModel.TextChanged += (_, _) => UpdatePreview();
        _color.TextChanged += (_, _) => UpdatePreview();
        _subscriber.IsCheckedChanged += (_, _) => UpdatePreview();
        _wash.IsCheckedChanged += (_, _) => UpdatePreview();
        _valet.IsCheckedChanged += (_, _) => UpdatePreview();
        SetEntryStage(false);
        ResetPreview();
    }

    private static void AddField(Panel panel, string label, Control control)
    {
        panel.Children.Add(Ui.Label(label));
        panel.Children.Add(control);
    }

    private void HandleEntryAction()
    {
        if (_isReadyToSave)
        {
            SaveEntry();
            return;
        }

        ShowEntry();
    }

    private void ShowEntry()
    {
        var subscriptionCode = _subscriptionCode.Text ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(subscriptionCode))
        {
            if (!LoadSubscription())
            {
                return;
            }
        }
        else if (!ValidateEntry())
        {
            return;
        }

        _isReadyToSave = true;
        _entryButton.Content = "Kaydet";
        SetEntryStage(true);
        UpdatePreview();
        if (string.IsNullOrWhiteSpace(subscriptionCode))
        {
            SetStatus("Bilgiler doğrulandı. Kaydet'e basarak araç girişini oluşturun.", "#90EE90");
        }
    }

    private bool ValidateEntry()
    {
        var plate = _plate.Text ?? string.Empty;
        var fullName = _name.Text ?? string.Empty;
        var phone = _phone.Text ?? string.Empty;
        var subscriptionCode = _subscriptionCode.Text ?? string.Empty;
        if (!ParkFlexValidator.IsPlateValid(plate))
        {
            SetStatus("Plaka formatı geçersiz. İl kodu, harfler ve rakamları kontrol edin.", "#FF4500");
            return false;
        }
        if (!ParkFlexValidator.IsFullNameValid(fullName))
        {
            SetStatus("Müşteri adı ve soyadı zorunludur.", "#FF4500");
            return false;
        }
        if (!ParkFlexValidator.IsPhoneValid(phone))
        {
            SetStatus("Telefon numarası geçersiz. Türkiye cep veya alan kodlu numarası girin.", "#FF4500");
            return false;
        }
        if (!string.IsNullOrWhiteSpace(subscriptionCode) &&
            !ParkFlexValidator.IsSubscriptionCodeValid(subscriptionCode))
        {
            SetStatus("Abone numarası AB-1001 veya PF-XXXXXXXX biçiminde olmalıdır.", "#FF4500");
            return false;
        }

        var isSubscriber = _subscriber.IsChecked == true;
        if (isSubscriber && !string.IsNullOrWhiteSpace(subscriptionCode) &&
            !string.Equals(
                ParkFlexValidator.NormalizeSubscriptionCode(subscriptionCode),
                _verifiedSubscriptionCode,
                StringComparison.Ordinal))
        {
            SetStatus("Aboneliği kullanmak için abone numarasını Göster ile doğrulayın.", "#FF4500");
            return false;
        }

        return true;
    }

    // Formu doğrular, aktif abone girişlerini engeller ve başarılı kayıtta park servisini çağırır.
    private void SaveEntry()
    {
        try
        {
            var plate = _plate.Text ?? string.Empty;
            var fullName = _name.Text ?? string.Empty;
            var phone = _phone.Text ?? string.Empty;
            var subscriptionCode = _subscriptionCode.Text ?? string.Empty;
            if (!ValidateEntry())
            {
                return;
            }

            var isSubscriber = _subscriber.IsChecked == true;
            if (isSubscriber && !string.IsNullOrWhiteSpace(subscriptionCode))
            {
                // Ekrandaki önceki doğrulamadan sonra araç aktif hale geldiyse ikinci girişe izin verme.
                var activeRecord = _parkService.FindActiveRecordBySubscriptionCode(subscriptionCode);
                if (activeRecord is not null)
                {
                    SetStatus(ActiveSubscriptionWarning(activeRecord), "#FF4500");
                    return;
                }
            }

            // Seçilen park yeri varsa servise iletilir; yoksa servis uygun boş yeri bulur.
            var entry = _parkService.EnterVehicle(
                plate,
                fullName,
                phone,
                _brandModel.Text ?? string.Empty,
                _color.Text ?? string.Empty,
                isSubscriber,
                _wash.IsChecked == true,
                _valet.IsChecked == true,
                _selectedSlotCode,
                isSubscriber ? subscriptionCode : null);

            var completionMessage = $"{plate.Trim().ToUpperInvariant()} plakalı araç {entry.SlotCode} yerine alındı." +
                                    (isSubscriber ? $" Abone No: {entry.SubscriptionCode}." : string.Empty);
            _plate.Clear();
            _name.Clear();
            _phone.Clear();
            _subscriptionCode.Clear();
            _verifiedSubscriptionCode = null;
            _brandModel.Clear();
            _color.Clear();
            _subscriber.IsChecked = false;
            _wash.IsChecked = false;
            _valet.IsChecked = false;
            ResetEntryState();
            SetStatus(completionMessage, "#90EE90");
            EntryCompleted?.Invoke(completionMessage);
        }
        catch (ArgumentException exception)
        {
            SetStatus(exception.Message, "#FF4500");
        }
        catch (InvalidOperationException exception)
        {
            SetStatus(exception.Message, "#FF4500");
        }
        catch (MySqlException exception)
        {
            SetStatus($"Veritabanı işlemi tamamlanamadı: {exception.Message}", "#FF4500");
        }
    }

    private bool LoadSubscription()
    {
        // Kodla müşteri/araç alanlarını doldurur; aktif kayıt varsa araç girişini durdurur.
        var code = ParkFlexValidator.NormalizeSubscriptionCode(_subscriptionCode.Text);
        _verifiedSubscriptionCode = null;
        if (!ParkFlexValidator.IsSubscriptionCodeValid(code))
        {
            SetStatus("Geçerli bir abone numarası girin (AB-1001 veya PF-XXXXXXXX).", "#FF4500");
            return false;
        }

        try
        {
            var subscriptions = _customerService.GetSubscriptionByCode(code);
            if (subscriptions.Rows.Count == 0)
            {
                SetStatus("Bu abone numarası bulunamadı veya aboneliği etkin değil.", "#FF4500");
                return false;
            }

            var subscription = subscriptions.Rows[0];
            _subscriptionCode.Text = code;
            _verifiedSubscriptionCode = code;
            _name.Text = Convert.ToString(subscription["FullName"]) ?? string.Empty;
            _phone.Text = Convert.ToString(subscription["Phone"]) ?? string.Empty;
            _plate.Text = Convert.ToString(subscription["Plate"]) ?? string.Empty;
            _brandModel.Text = Convert.ToString(subscription["BrandModel"]) ?? string.Empty;
            _color.Text = Convert.ToString(subscription["Color"]) ?? string.Empty;
            _subscriber.IsChecked = Convert.ToBoolean(subscription["IsSubscriber"]);

            var activeRecord = _parkService.FindActiveRecordBySubscriptionCode(code);
            if (activeRecord is not null)
            {
                SetStatus(ActiveSubscriptionWarning(activeRecord), "#FF4500");
                return false;
            }

            SetStatus("Abonelik doğrulandı; müşteri ve araç bilgileri dolduruldu.", "#90EE90");
            return true;
        }
        catch (MySqlException exception)
        {
            SetStatus($"Abonelik bilgisi alınamadı: {exception.Message}", "#FF4500");
            return false;
        }
        catch (InvalidOperationException exception)
        {
            SetStatus(exception.Message, "#FF4500");
            return false;
        }
        catch (ArgumentException exception)
        {
            SetStatus(exception.Message, "#FF4500");
            return false;
        }
    }

    private static string ActiveSubscriptionWarning(ParkFlex.Models.ParkRecord record) =>
        $"{record.Plate} plakalı araç zaten {record.SlotCode} yerinde aktif park halinde. " +
        "Mükerrer giriş engellendi.";

    private void ResetEntryState(bool clearVerifiedSubscription = false)
    {
        _isReadyToSave = false;
        _entryButton.Content = "Göster";
        SetEntryStage(false);
        ResetPreview();
        if (clearVerifiedSubscription)
        {
            _verifiedSubscriptionCode = null;
        }
    }

    private void SetStatus(string message, string color)
    {
        _status.Text = message;
        _status.Foreground = Ui.Brush(color);
    }

    private StackPanel CreateStageIndicator()
    {
        var indicator = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Avalonia.Thickness(0, 0, 0, 10)
        };
        indicator.Children.Add(_stageOne);
        indicator.Children.Add(new TextBlock
        {
            Text = "→",
            FontSize = 18,
            Foreground = Ui.Brush("#A3A3A3"),
            VerticalAlignment = VerticalAlignment.Center
        });
        indicator.Children.Add(_stageTwo);
        return indicator;
    }

    private static Border CreateStageBadge(string text) => new()
    {
        CornerRadius = new Avalonia.CornerRadius(16),
        Padding = new Avalonia.Thickness(13, 7),
        Child = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = Avalonia.Media.FontWeight.SemiBold
        }
    };

    private Border CreatePreviewCard()
    {
        var preview = new StackPanel { Spacing = 10 };
        preview.Children.Add(new TextBlock
        {
            Text = "Araç & Abonelik Önizleme",
            FontSize = 20,
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
            Margin = new Avalonia.Thickness(0, 0, 0, 4)
        });
        preview.Children.Add(_previewState);

        var details = new StackPanel { Spacing = 10 };
        details.Children.Add(_previewPlate);
        details.Children.Add(_previewSubscription);
        details.Children.Add(_previewLastEntry);
        details.Children.Add(_previewExtras);
        var detailsBorder = new Border
        {
            Background = Ui.Brush("#262626"),
            CornerRadius = new Avalonia.CornerRadius(8),
            Padding = new Avalonia.Thickness(16),
            Child = details
        };
        preview.Children.Add(detailsBorder);

        var estimateBorder = new Border
        {
            Background = Ui.Brush("#332A24"),
            CornerRadius = new Avalonia.CornerRadius(8),
            Padding = new Avalonia.Thickness(16),
            Child = _previewEstimate
        };
        preview.Children.Add(estimateBorder);
        return Ui.Card(preview);
    }

    private static TextBlock CreatePreviewValue(string text) => new()
    {
        Text = text,
        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        Foreground = Ui.Brush("#DADADA")
    };

    private void UpdatePreview()
    {
        var plate = (_plate.Text ?? string.Empty).Trim();
        var code = ParkFlexValidator.NormalizeSubscriptionCode(_subscriptionCode.Text);
        var isSubscriber = _subscriber.IsChecked == true;
        var hasWash = _wash.IsChecked == true;
        var hasValet = _valet.IsChecked == true;
        var hasPlate = !string.IsNullOrWhiteSpace(plate);

        _previewState.Text = hasPlate ? "Önizleme hazır" : "Bekleme";
        _previewState.Foreground = Ui.Brush(hasPlate ? "#90EE90" : "#A3A3A3");
        _previewPlate.Text = hasPlate ? plate.ToUpperInvariant() : "—";
        _previewSubscription.Text = isSubscriber
            ? $"Abone durumu: Aktif • No: {(string.IsNullOrWhiteSpace(code) ? "—" : code)}"
            : "Abone durumu: Standart";
        _previewLastEntry.Text = hasPlate
            ? $"Son giriş: Yeni giriş ({DateTime.Now:dd.MM.yyyy HH:mm})"
            : "Son giriş: —";

        var extras = new List<string>();
        if (hasWash) extras.Add("Araç yıkama");
        if (hasValet) extras.Add("Vale hizmeti");
        _previewExtras.Text = extras.Count == 0
            ? "Ek hizmetler: Seçilmedi"
            : $"Ek hizmetler: {string.Join(" • ", extras)}";

        var estimate = ParkService.HourlyRate +
                       (hasWash ? ParkService.WashFee : 0m) +
                       (hasValet ? ParkService.ValetFee : 0m);
        _previewEstimate.Text = hasPlate
            ? $"Tahmini ücret: {estimate:C2}\n(1 saat park ücreti + seçili ek hizmetler)"
            : "Tahmini ücret: —";
    }

    private void ResetPreview()
    {
        _previewState.Text = "Bekleme";
        _previewState.Foreground = Ui.Brush("#A3A3A3");
        _previewPlate.Text = "—";
        _previewSubscription.Text = "Abone durumu: Bekleniyor";
        _previewLastEntry.Text = "Son giriş: —";
        _previewExtras.Text = "Ek hizmetler: Bekleniyor";
        _previewEstimate.Text = "Tahmini ücret: —";
    }

    private void SetEntryStage(bool isReadyToSave)
    {
        var activeBrush = Ui.Brush(isReadyToSave ? "#2E9D62" : "#E50914");
        var inactiveBrush = Ui.Brush("#3A3A3A");
        var activeTextBrush = Ui.Brush("#FFFFFF");
        var inactiveTextBrush = Ui.Brush("#A3A3A3");

        _stageOne.Background = isReadyToSave ? Ui.Brush("#2E9D62") : activeBrush;
        if (_stageOne.Child is TextBlock stageOneText)
        {
            stageOneText.Foreground = activeTextBrush;
        }
        _stageTwo.Background = isReadyToSave ? activeBrush : inactiveBrush;
        if (_stageTwo.Child is TextBlock stageTwoText)
        {
            stageTwoText.Foreground = isReadyToSave ? activeTextBrush : inactiveTextBrush;
        }
        _entryButton.Background = isReadyToSave ? Ui.Brush("#2E9D62") : Ui.Brush("#E50914");
        _entryButton.Foreground = Ui.Brush("#FFFFFF");
    }
}
