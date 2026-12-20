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
    // Kaydedilecek abone numarasının kullanıcı tarafından gerçekten sorgulandığını izler.
    private string? _verifiedSubscriptionCode;

    private readonly string? _selectedSlotCode;

    public event Action<string>? EntryCompleted;

    public VehicleEntryPage(string? selectedSlotCode = null)
    {
        _selectedSlotCode = selectedSlotCode;
        var form = new StackPanel { Spacing = 2 };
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
        AddField(form, "Müşteri adı soyadı", _name);
        AddField(form, "Telefon", _phone);
        var subscriptionRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        _subscriptionCode.Width = 260;
        subscriptionRow.Children.Add(_subscriptionCode);
        var getSubscription = new Button { Content = "Getir / Doğrula" };
        getSubscription.Click += (_, _) => LoadSubscription();
        subscriptionRow.Children.Add(getSubscription);
        // Hızlı işlem, önce bilgileri ve aktiflik durumunu kontrol edip ardından aynı kayıt akışını çağırır.
        var quickEntry = new Button { Content = "Abone No ile Giriş" };
        quickEntry.Click += (_, _) => QuickEnterBySubscription();
        subscriptionRow.Children.Add(quickEntry);
        AddField(form, "Abone No", subscriptionRow);
        AddField(form, "Marka / model (isteğe bağlı)", _brandModel);
        AddField(form, "Renk (isteğe bağlı)", _color);
        form.Children.Add(_subscriber);
        form.Children.Add(_wash);
        form.Children.Add(_valet);
        var save = new Button
        {
            Content = "GİRİŞ KAYDI OLUŞTUR",
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Avalonia.Thickness(0, 14, 0, 4)
        };
        save.Click += (_, _) => SaveEntry();
        form.Children.Add(save);
        form.Children.Add(_status);
        var card = Ui.Card(form);
        card.MaxWidth = 820;
        card.HorizontalAlignment = HorizontalAlignment.Left;
        Content = Ui.Page("Araç Girişi", card);
    }

    private static void AddField(Panel panel, string label, Control control)
    {
        panel.Children.Add(Ui.Label(label));
        panel.Children.Add(control);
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
            if (!ParkFlexValidator.IsPlateValid(plate))
            {
                SetStatus("Plaka formatı geçersiz. İl kodu, harfler ve rakamları kontrol edin.", "#FF4500");
                return;
            }
            if (!ParkFlexValidator.IsFullNameValid(fullName))
            {
                SetStatus("Müşteri adı ve soyadı zorunludur.", "#FF4500");
                return;
            }
            if (!ParkFlexValidator.IsPhoneValid(phone))
            {
                SetStatus("Telefon numarası geçersiz. Türkiye cep veya alan kodlu numarası girin.", "#FF4500");
                return;
            }
            if (!string.IsNullOrWhiteSpace(subscriptionCode) &&
                !ParkFlexValidator.IsSubscriptionCodeValid(subscriptionCode))
            {
                SetStatus("Abone numarası AB-1001 veya PF-XXXXXXXX biçiminde olmalıdır.", "#FF4500");
                return;
            }

            var isSubscriber = _subscriber.IsChecked == true;
            if (isSubscriber && !string.IsNullOrWhiteSpace(subscriptionCode) &&
                !string.Equals(
                    ParkFlexValidator.NormalizeSubscriptionCode(subscriptionCode),
                    _verifiedSubscriptionCode,
                    StringComparison.Ordinal))
            {
                SetStatus("Aboneliği kullanmak için abone numarasını Getir / Doğrula ile doğrulayın.", "#FF4500");
                return;
            }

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
            SetStatus(completionMessage, "#90EE90");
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

    private void QuickEnterBySubscription()
    {
        // Tek tıklama işlemi ancak abone bilgileri bulundu ve araç içeride değilse devam eder.
        if (LoadSubscription())
        {
            SaveEntry();
        }
    }

    private bool LoadSubscription()
    {
        // Kodla müşteri/araç alanlarını doldurur; aktif kayıt varsa hızlı girişi durdurur.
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

    private void SetStatus(string message, string color)
    {
        _status.Text = message;
        _status.Foreground = Ui.Brush(color);
    }
}
