namespace Producer.Models;

public sealed class Instrument
{
    public int Id { get; set; }
    public string Isin { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string InstrumentType { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}
