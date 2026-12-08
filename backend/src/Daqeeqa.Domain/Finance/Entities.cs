namespace Daqeeqa.Domain.Finance;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class CashEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid CourierId { get; init; }
    public Guid? OrderId { get; init; }
    public required string Kind { get; init; }
    public long AmountMinor { get; init; }
    public required string Currency { get; init; }
    public required string Reference { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Settlement
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid CourierId { get; init; }
    public long RequestedAmountMinor { get; init; }
    public required string Currency { get; init; }
    public required string Status { get; set; }
    public DateTimeOffset RequestedAt { get; init; }
    public Guid? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReceiptReference { get; set; }
}

public sealed class SettlementItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid SettlementId { get; init; }
    public Guid CashEntryId { get; init; }
    public long AmountMinor { get; init; }
}
