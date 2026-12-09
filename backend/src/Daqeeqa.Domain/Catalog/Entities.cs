namespace Daqeeqa.Domain.Catalog;

// Persistence-neutral foundation. Business methods and policies are implemented in BE tasks.
public sealed class Restaurant
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public required string Name { get; init; }
    public string? Phone { get; init; }
    public string? Address { get; init; }
    public required string Status { get; set; }
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Menu
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid RestaurantId { get; init; }
    public required string Name { get; init; }
    public bool IsActive { get; set; }
}

public sealed class Category
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public required string Name { get; init; }
    public bool IsActive { get; set; }
    public int SortOrder { get; init; }
}

public sealed class Meal
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid MenuId { get; init; }
    public Guid CategoryId { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public long AmountMinor { get; init; }
    public required string Currency { get; init; }
    public bool IsAvailable { get; set; }
    public string? ImageKey { get; init; }
}

public sealed class OptionGroup
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid MealId { get; init; }
    public required string Name { get; init; }
    public int MinSelections { get; init; }
    public int MaxSelections { get; init; }
}

public sealed class MealOption
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid OptionGroupId { get; init; }
    public required string Name { get; init; }
    public long AmountMinor { get; init; }
    public required string Currency { get; init; }
    public bool IsAvailable { get; set; }
}

public sealed class Offer
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public required string Name { get; init; }
    public required string Kind { get; init; }
    public long Value { get; init; }
    public string? Currency { get; init; }
    public DateTimeOffset StartsAt { get; init; }
    public DateTimeOffset EndsAt { get; init; }
    public required string Status { get; set; }
}

public sealed class OfferMeal
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid OfferId { get; init; }
    public Guid MealId { get; init; }
}

public sealed class Favorite
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid UserId { get; init; }
    public Guid MealId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class RestaurantOpeningInterval
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public Guid RestaurantId { get; init; }
    public DayOfWeek Day { get; init; }
    public int StartMinute { get; init; }
    public int EndMinute { get; init; }
}
