namespace ParkFlex.Models;

public sealed class ParkHistoryRow
{
    public string Plate { get; init; } = string.Empty;
    public string Customer { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string Vehicle { get; init; } = string.Empty;
    public string Slot { get; init; } = string.Empty;
    public string EntryTime { get; init; } = string.Empty;
    public string ExitTime { get; init; } = string.Empty;
    public string Duration { get; init; } = string.Empty;
    public string Subscriber { get; init; } = string.Empty;
    public string Wash { get; init; } = string.Empty;
    public string Valet { get; init; } = string.Empty;
    public string Fee { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}
