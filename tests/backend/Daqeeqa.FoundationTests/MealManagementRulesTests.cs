using Daqeeqa.Domain.Catalog;

namespace Daqeeqa.FoundationTests;

public sealed class MealManagementRulesTests
{
    private static MealEdit Edit(params OptionGroupEdit[] groups)=>new(Guid.NewGuid(),"Synthetic",null,1000,true,groups);
    private static OptionEdit Option(Guid? id=null)=>new(id,"Synthetic option",100,true);
    private static OptionGroupEdit Group(Guid? id=null,params OptionEdit[] options)=>new(id,"Synthetic group",0,options.Length,options);

    [Fact]
    public void AcceptsValidNewAggregateAndZeroPricedOptions()
    {
        var edit=Edit(Group(null,new OptionEdit(null,"No charge",0,true)));
        Assert.True(MealManagementRules.IsValid(edit));
        Assert.True(MealManagementRules.PreservesIdentities(edit,[],[]));
    }

    [Theory]
    [InlineData(-1,1)]
    [InlineData(2,1)]
    [InlineData(0,2)]
    public void RejectsInvalidSelectionBounds(int min,int max)
        =>Assert.False(MealManagementRules.IsValid(Edit(new OptionGroupEdit(null,"Group",min,max,[Option()]))));

    [Fact]
    public void RejectsNegativePricesAndDuplicateOrEmptyIdentifiers()
    {
        var id=Guid.NewGuid();
        Assert.False(MealManagementRules.IsValid(Edit() with{AmountMinor=-1}));
        Assert.False(MealManagementRules.IsValid(Edit(Group(null,Option() with{AmountMinor=-1}))));
        Assert.False(MealManagementRules.IsValid(Edit(Group(id),Group(id))));
        Assert.False(MealManagementRules.IsValid(Edit(Group(null,Option(id),Option(id)))));
        Assert.False(MealManagementRules.IsValid(Edit(Group(Guid.Empty))));
        Assert.False(MealManagementRules.IsValid(Edit(Group(null,Option(Guid.Empty)))));
    }

    [Fact]
    public void EnforcesAggregateTechnicalLimits()
    {
        Assert.False(MealManagementRules.IsValid(Edit(Enumerable.Range(0,21).Select(_=>Group()).ToArray())));
        Assert.False(MealManagementRules.IsValid(Edit(Group(null,Enumerable.Range(0,21).Select(_=>Option()).ToArray()))));
        Assert.False(MealManagementRules.IsValid(Edit() with{Description=new string('a',2001)}));
        Assert.False(MealManagementRules.IsValid(Edit() with{Name=" "}));
    }

    [Fact]
    public void ExistingOptionsCannotBeOmittedMovedOrReplacedWithUnknownIdentifiers()
    {
        var g=new OptionGroup{MealId=Guid.NewGuid(),Name="Original"};
        var h=new OptionGroup{MealId=g.MealId,Name="Second"};
        var o=new MealOption{OptionGroupId=g.Id,Name="Existing",Currency="YER"};
        Assert.True(MealManagementRules.PreservesIdentities(Edit(Group(g.Id,Option(o.Id) with{IsAvailable=false}),Group(h.Id)),[g,h],[o]));
        Assert.False(MealManagementRules.PreservesIdentities(Edit(Group(g.Id),Group(h.Id)),[g,h],[o]));
        Assert.False(MealManagementRules.PreservesIdentities(Edit(Group(g.Id),Group(h.Id,Option(o.Id))),[g,h],[o]));
        Assert.False(MealManagementRules.PreservesIdentities(Edit(Group(g.Id,Option(Guid.NewGuid())),Group(h.Id)),[g,h],[o]));
        Assert.False(MealManagementRules.PreservesIdentities(Edit(Group(g.Id,Option(o.Id))),[g,h],[o]));
    }
}
