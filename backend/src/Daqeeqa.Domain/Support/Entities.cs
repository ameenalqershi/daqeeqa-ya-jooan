namespace Daqeeqa.Domain.Support;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class Ticket
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid CustomerId { get; init; }
    public Guid? OrderId { get; init; }
    public required string Subject { get; init; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public Guid? AssignedToId { get; set; }
}

public sealed class Message
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid TicketId { get; init; }
    public Guid SenderId { get; init; }
    public required string Body { get; init; }
    public Guid ClientMessageId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
