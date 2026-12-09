using Daqeeqa.Domain.Catalog;

namespace Daqeeqa.FoundationTests;

public sealed class MealSelectionRulesTests
{
    private static Meal Meal(bool available=true)=>new(){Name="Synthetic meal",Currency="YER",AmountMinor=100,IsAvailable=available};
    private static OptionGroup Group(Meal meal,int min=1,int max=2)
        =>new(){MealId=meal.Id,Name="Synthetic group",MinSelections=min,MaxSelections=max};
    private static MealOption Option(OptionGroup group,bool available=true,string currency="YER")
        =>new(){OptionGroupId=group.Id,Name="Synthetic option",AmountMinor=10,Currency=currency,IsAvailable=available};

    [Theory]
    [InlineData(true,true,true,true,true)]
    [InlineData(false,true,true,true,false)]
    [InlineData(true,false,true,true,false)]
    [InlineData(true,true,false,true,false)]
    [InlineData(true,true,true,false,false)]
    public void AvailabilityRequiresEveryLevel(bool restaurant,bool menu,bool category,bool meal,bool expected)
        =>Assert.Equal(expected,MealSelectionRules.IsAvailable(restaurant,menu,category,meal));

    [Fact]
    public void RequiredAndMaximumSelectionsAreEnforced()
    {
        var meal=Meal();var group=Group(meal);var a=Option(group);var b=Option(group);var c=Option(group);
        Assert.Equal(MealSelectionOutcome.Valid,MealSelectionRules.Validate(meal,[group],[a,b,c],[a.Id]));
        Assert.Equal(MealSelectionOutcome.Valid,MealSelectionRules.Validate(meal,[group],[a,b,c],[a.Id,b.Id]));
        Assert.Equal(MealSelectionOutcome.SelectionCountOutsideBounds,MealSelectionRules.Validate(meal,[group],[a,b,c],[]));
        Assert.Equal(MealSelectionOutcome.SelectionCountOutsideBounds,MealSelectionRules.Validate(meal,[group],[a,b,c],[a.Id,b.Id,c.Id]));
    }

    [Fact]
    public void DuplicateUnknownAndUnavailableOptionsAreRejected()
    {
        var meal=Meal();var group=Group(meal);var a=Option(group);var b=Option(group,false);
        Assert.Equal(MealSelectionOutcome.DuplicateSelection,MealSelectionRules.Validate(meal,[group],[a,b],[a.Id,a.Id]));
        Assert.Equal(MealSelectionOutcome.UnknownOption,MealSelectionRules.Validate(meal,[group],[a,b],[Guid.NewGuid()]));
        Assert.Equal(MealSelectionOutcome.UnavailableOption,MealSelectionRules.Validate(meal,[group],[a,b],[b.Id]));
    }

    [Fact]
    public void ForeignGroupsMismatchedCurrenciesAndDuplicateCatalogRowsFailClosed()
    {
        var meal=Meal();var group=Group(meal);var foreign=Group(Meal());var option=Option(group);
        Assert.Equal(MealSelectionOutcome.InvalidCatalog,MealSelectionRules.Validate(meal,[foreign],[],[]));
        Assert.Equal(MealSelectionOutcome.InvalidCatalog,MealSelectionRules.Validate(meal,[group],[Option(foreign)],[]));
        Assert.Equal(MealSelectionOutcome.InvalidCatalog,MealSelectionRules.Validate(meal,[group],[Option(group,true,"USD")],[]));
        Assert.Equal(MealSelectionOutcome.InvalidCatalog,MealSelectionRules.Validate(meal,[group,group],[option],[]));
        Assert.Equal(MealSelectionOutcome.InvalidCatalog,MealSelectionRules.Validate(meal,[group],[option,option],[]));
    }

    [Fact]
    public void RequiredOptionsMustBeAvailableAndAllGroupsMustSatisfyBounds()
    {
        var meal=Meal();var group=Group(meal,2,2);var a=Option(group);var b=Option(group,false);
        Assert.Equal(MealSelectionOutcome.UnavailableMeal,MealSelectionRules.Validate(meal,[group],[a,b],[a.Id]));
        var optional=Group(meal,0,1);var optionalItem=Option(optional);
        Assert.Equal(MealSelectionOutcome.Valid,MealSelectionRules.Validate(meal,[optional],[optionalItem],[]));
        Assert.Equal(MealSelectionOutcome.Valid,MealSelectionRules.Validate(meal,[],[],[]));
        Assert.Equal(MealSelectionOutcome.UnavailableMeal,MealSelectionRules.Validate(Meal(false),[],[],[]));
    }
}
