namespace ParkFlex.Models;

// Haritada gösterilen park yerinin kodunu ve doluluk durumunu taşır.
public sealed class ParkSlot
{
    public int Id { get; set; }
    public string SlotCode { get; set; } = string.Empty;
    public bool IsOccupied { get; set; }
}
