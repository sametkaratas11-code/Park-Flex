namespace ParkFlex.Models;

public sealed class Vehicle
{
    public int Id { get; set; }
    public string Plate { get; set; } = string.Empty;
    public string BrandModel { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public bool IsSubscriber { get; set; }
    public int? CustomerId { get; set; }
}
