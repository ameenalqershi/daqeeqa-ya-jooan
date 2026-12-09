namespace Daqeeqa.Domain.Catalog;

public enum MealSelectionOutcome
{
    Valid, InvalidCatalog, UnavailableMeal, DuplicateSelection, UnknownOption,
    UnavailableOption, SelectionCountOutsideBounds
}

public static class MealSelectionRules
{
    public static bool IsAvailable(bool restaurantAcceptsOrders,bool menuActive,bool categoryActive,bool mealAvailable)
        =>restaurantAcceptsOrders&&menuActive&&categoryActive&&mealAvailable;

    /// <summary>Validates distinct option identifiers against the authoritative meal catalog.</summary>
    public static MealSelectionOutcome Validate(Meal meal,IReadOnlyCollection<OptionGroup> groups,
        IReadOnlyCollection<MealOption> options,IReadOnlyCollection<Guid> selectedIds)
    {
        ArgumentNullException.ThrowIfNull(meal);
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(selectedIds);
        if(!meal.IsAvailable)return MealSelectionOutcome.UnavailableMeal;
        if(meal.Id==Guid.Empty||meal.AmountMinor<0||string.IsNullOrWhiteSpace(meal.Currency))
            return MealSelectionOutcome.InvalidCatalog;
        var byGroup=new Dictionary<Guid,OptionGroup>();
        foreach(var group in groups)
            if(group.Id==Guid.Empty||group.MealId!=meal.Id||group.MinSelections<0||group.MaxSelections<group.MinSelections
               ||!byGroup.TryAdd(group.Id,group))return MealSelectionOutcome.InvalidCatalog;
        var byOption=new Dictionary<Guid,MealOption>();
        var availableCounts=new Dictionary<Guid,int>();
        foreach(var option in options)
        {
            if(option.Id==Guid.Empty||!byGroup.ContainsKey(option.OptionGroupId)||option.AmountMinor<0
               ||!string.Equals(option.Currency,meal.Currency,StringComparison.Ordinal)||!byOption.TryAdd(option.Id,option))
                return MealSelectionOutcome.InvalidCatalog;
            if(option.IsAvailable)availableCounts[option.OptionGroupId]=availableCounts.GetValueOrDefault(option.OptionGroupId)+1;
        }
        if(byGroup.Values.Any(group=>group.MinSelections>availableCounts.GetValueOrDefault(group.Id)))
            return MealSelectionOutcome.UnavailableMeal;
        var seen=new HashSet<Guid>();
        var counts=new Dictionary<Guid,int>();
        foreach(var id in selectedIds)
        {
            if(!seen.Add(id))return MealSelectionOutcome.DuplicateSelection;
            if(!byOption.TryGetValue(id,out var option))return MealSelectionOutcome.UnknownOption;
            if(!option.IsAvailable)return MealSelectionOutcome.UnavailableOption;
            counts[option.OptionGroupId]=counts.GetValueOrDefault(option.OptionGroupId)+1;
        }
        return byGroup.Values.Any(group=>counts.GetValueOrDefault(group.Id)<group.MinSelections
                   ||counts.GetValueOrDefault(group.Id)>group.MaxSelections)
            ?MealSelectionOutcome.SelectionCountOutsideBounds:MealSelectionOutcome.Valid;
    }
}
