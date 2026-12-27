namespace ParkFlex.Models;

// Müşteriye bağlı araç bilgilerini temsil eder; park giriş ve çıkışları ParkRecords'ta tutulur.
public sealed class Vehicle
{
    public int Id { get; set; }

    // Plaka, araç kaydını diğer araçlardan ayıran benzersiz bilgidir.
    public string Plate { get; set; } = string.Empty;
    public string BrandModel { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public bool IsSubscriber { get; set; }
    // Abone aracını tekil biçimde bulmak için kullanılan, abone olmayanlarda boş kalan kod.
    public string? SubscriptionCode { get; set; }

    // Müşteri silinirse araç kaydı korunur ve bu alan boş kalabilir.
    public int? CustomerId { get; set; }
}
