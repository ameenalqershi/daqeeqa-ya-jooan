namespace Daqeeqa.Domain.Operations;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class AuditEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid? ActorId { get; init; }
    public required string Action { get; init; }
    public required string TargetType { get; init; }
    public Guid? TargetId { get; init; }
    public required string CorrelationId { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}

public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public required string Kind { get; init; }
    public required string Payload { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int Attempts { get; set; }
}

public sealed class IdempotencyRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid ActorId { get; init; }
    public required string Operation { get; init; }
    public required string Key { get; init; }
    public required string RequestHash { get; init; }
    public Guid? ResponseReference { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}
