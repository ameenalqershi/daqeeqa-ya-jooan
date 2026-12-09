using Daqeeqa.Infrastructure.Catalog;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;

public sealed class CatalogQueryTranslationTests
{
    private static DaqeeqaDbContext Db()=>new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql("Host=localhost;Database=synthetic;Username=synthetic").Options);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PagedMealQueryTranslatesFilteringAndPagingBeforeProjection(bool filterCategory)
    {
        using var db=Db();
        var reader=new PostgresCatalogReader(db);
        var sql=reader.MealPageQuery(Guid.NewGuid(),filterCategory?Guid.NewGuid():null,3,2).ToQueryString();
        Assert.Contains("WHERE",sql);
        Assert.Contains("ORDER BY",sql);
        Assert.Contains("LIMIT",sql);
        Assert.Contains("OFFSET",sql);
        Assert.Contains("RestaurantId",sql);
        Assert.Contains("IsActive",sql);
        if(filterCategory)Assert.Contains("categoryId",sql,StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DetailQueryTranslatesMealIdentityPredicate()
    {
        using var db=Db();
        var sql=new PostgresCatalogReader(db).MealDetailQuery(Guid.NewGuid()).Take(2).ToQueryString();
        Assert.Contains("WHERE",sql);
        Assert.Contains("mealId",sql,StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LIMIT",sql);
    }
}
