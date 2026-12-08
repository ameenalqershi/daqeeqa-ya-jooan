namespace Daqeeqa.Domain.Geography;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class Address
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid UserId { get; init; }
    public required string Label { get; init; }
    public required string Street { get; init; }
    public string? Landmark { get; init; }
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Zone
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public required string Name { get; init; }
    public required string BoundaryJson { get; init; }
    public bool IsActive { get; set; }
}

public sealed class DeliveryRate
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid ZoneId { get; init; }
    public long AmountMinor { get; init; }
    public required string Currency { get; init; }
    public DateTimeOffset EffectiveFrom { get; init; }
    public DateTimeOffset? EffectiveTo { get; init; }
}
