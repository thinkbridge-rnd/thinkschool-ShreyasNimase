namespace QuotesApi.Data;

public sealed class OutboxMessage
{
    public const int MaxTypeLength = 100;
    public const int MaxPayloadLength = 1000;
    public const int MaxLastErrorLength = 200;

    public int Id { get; init; }
    public required string MessageId { get; init; }
    public required string Type { get; init; }
    public required string Payload { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
    public DateTime? SentAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
