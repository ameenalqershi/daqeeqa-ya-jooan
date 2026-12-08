namespace Daqeeqa.Domain.Delivery;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class Delivery
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid OrderId { get; init; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Assignment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid DeliveryId { get; init; }
    public Guid CourierId { get; init; }
    public required string Status { get; set; }
    public DateTimeOffset OfferedAt { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
    public DateTimeOffset? AcceptedAt { get; set; }
}

public sealed class LocationSample
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid CourierId { get; init; }
    public Guid? DeliveryId { get; init; }
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public DateTimeOffset CapturedAt { get; init; }
    public long Sequence { get; init; }
    public Guid StreamId { get; init; }
}
