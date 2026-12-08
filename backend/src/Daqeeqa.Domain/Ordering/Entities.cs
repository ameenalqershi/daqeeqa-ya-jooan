namespace Daqeeqa.Domain.Ordering;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class Order
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid CustomerId { get; init; }
    public Guid AddressId { get; init; }
    public required string Status { get; set; }
    public required string Currency { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public required string AddressSnapshot { get; init; }
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
}

public sealed class OrderItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid OrderId { get; init; }
    public Guid MealId { get; init; }
    public required string MealName { get; init; }
    public int Quantity { get; init; }
    public long UnitAmountMinor { get; init; }
    public required string Currency { get; init; }
}

public sealed class OrderItemOption
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid OrderItemId { get; init; }
    public Guid MealOptionId { get; init; }
    public required string OptionName { get; init; }
    public long UnitAmountMinor { get; init; }
    public required string Currency { get; init; }
    public int Quantity { get; init; }
}

public sealed class PriceSnapshot
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid OrderId { get; init; }
    public long SubtotalMinor { get; init; }
    public long DiscountMinor { get; init; }
    public long DeliveryMinor { get; init; }
    public long TotalMinor { get; init; }
    public required string Currency { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class OrderHistory
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid OrderId { get; init; }
    public Guid? ActorId { get; init; }
    public string? FromStatus { get; init; }
    public required string ToStatus { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public string? ReasonCode { get; init; }
}
