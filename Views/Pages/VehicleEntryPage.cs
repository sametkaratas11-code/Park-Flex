using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MySql.Data.MySqlClient;
using ParkFlex.Services;

namespace ParkFlex.Views.Pages;

public sealed class VehicleEntryPage : UserControl
{
    private readonly ParkService _parkService = new();
    private readonly TextBox _plate = Ui.Input();
    private readonly TextBox _name = Ui.Input();
    private readonly TextBox _phone = Ui.Input();
    private readonly TextBox _brandModel = Ui.Input();
    private readonly TextBox _color = Ui.Input();
    private readonly CheckBox _subscriber = new() { Content = "Abone araç" };
    private readonly CheckBox _wash = new() { Content = "Araç yıkama (+₺200)" };
    private readonly CheckBox _valet = new() { Content = "Vale hizmeti (+₺100)" };
    private readonly TextBlock _status = Ui.Message();

    private readonly string? _selectedSlotCode;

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

    private void SaveEntry()
    {
        try
        {
            var plate = _plate.Text ?? string.Empty;
            // Seçilen park yeri varsa servise iletilir; yoksa servis uygun boş yeri bulur.
            var slotCode = _parkService.EnterVehicle(
                plate,
                _name.Text ?? string.Empty,
                _phone.Text ?? string.Empty,
                _brandModel.Text ?? string.Empty,
                _color.Text ?? string.Empty,
                _subscriber.IsChecked == true,
                _wash.IsChecked == true,
                _valet.IsChecked == true,
                _selectedSlotCode);

            SetStatus($"{plate.Trim().ToUpperInvariant()} plakalı araç {slotCode} yerine alındı.", "#90EE90");
            _plate.Clear();
            _name.Clear();
            _phone.Clear();
            _brandModel.Clear();
            _color.Clear();
            _subscriber.IsChecked = false;
            _wash.IsChecked = false;
            _valet.IsChecked = false;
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

    private void SetStatus(string message, string color)
    {
        _status.Text = message;
        _status.Foreground = Ui.Brush(color);
    }
}
