namespace ParkFlex.Models;

// Bir aracın otoparka girişinden çıkışına kadar tutulan park işlemi bilgilerini taşır.
public sealed class ParkRecord
{
    public int Id { get; set; }
    public string Plate { get; set; } = string.Empty;
    // Aktif park sorgularında çıkış ekranının abone numarasını göstermesini sağlar.
    public string SubscriptionCode { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string BrandModel { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string SlotCode { get; set; } = string.Empty;
    public DateTime EntryTime { get; set; }
    public DateTime? ExitTime { get; set; }
    public bool IsSubscriber { get; set; }
    public bool HasWash { get; set; }
    public bool HasValet { get; set; }
    public decimal TotalFee { get; set; }
    public bool IsActive { get; set; }
}
