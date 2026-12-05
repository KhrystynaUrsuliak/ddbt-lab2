using MongoDB.Bson.Serialization.Attributes;

namespace Consumer.Models;

public sealed class InstrumentDocument
{
    [BsonId]
    public int Id { get; set; }

    [BsonElement("isin")]
    public string Isin { get; set; } = string.Empty;

    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("instrumentType")]
    public string InstrumentType { get; set; } = string.Empty;

    [BsonElement("currency")]
    public string Currency { get; set; } = string.Empty;

    [BsonElement("updatedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UpdatedAt { get; set; }
}
