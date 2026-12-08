namespace Daqeeqa.Domain.Identity;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class User
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public required string Phone { get; init; }
    public required string Name { get; init; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public string? Email { get; init; }
}

public sealed class Role
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public required string Code { get; init; }
    public required string Name { get; init; }
}

public sealed class UserRole
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid UserId { get; init; }
    public Guid RoleId { get; init; }
    public DateTimeOffset AssignedAt { get; init; }
}

public sealed class Session
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid UserId { get; init; }
    public required string TokenHash { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class CourierProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid UserId { get; init; }
    public required string VehicleType { get; init; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}
