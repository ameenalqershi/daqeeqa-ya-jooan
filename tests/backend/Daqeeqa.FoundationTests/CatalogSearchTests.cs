using Daqeeqa.Application.Catalog;

namespace Daqeeqa.FoundationTests;

public sealed class CatalogSearchTests
{
    [Theory]
    [InlineData("  برجر  ","برجر")]
    [InlineData(null,"")]
    [InlineData("","")]
    public void SearchNormalizesWhitespace(string? input,string expected)
    {
        Assert.True(CatalogSearch.TryNormalize(input,out var term));
        Assert.Equal(expected,term);
    }
    [Fact]
    public void SearchRejectsControlsAndExcessiveInput()
    {
        Assert.False(CatalogSearch.TryNormalize("a\nb",out _));
        Assert.False(CatalogSearch.TryNormalize(new string('x',101),out _));
    }
    [Fact]
    public void WildcardsAreLiteral()
        =>Assert.Equal(@"%a\%\_\\b%",CatalogSearch.LikePattern(@"a%_\b"));
}
