namespace ParkFlex.Models;

public sealed class ParkSlot
{
    public int Id { get; set; }
    public string SlotCode { get; set; } = string.Empty;
    public bool IsOccupied { get; set; }
}
