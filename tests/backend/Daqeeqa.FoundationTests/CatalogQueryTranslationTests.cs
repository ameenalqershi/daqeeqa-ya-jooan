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
    [Fact]
    public void CustomerSearchTranslatesLiteralPatternAndVisibilityPredicates()
    {
        using var db=Db();
        var reader=new PostgresCustomerCatalogReader(db,new Clock(),new PostgresCatalogReader(db));
        var sql=reader.SearchQuery(Guid.NewGuid(),Guid.NewGuid(),"50%_special",2,3).ToQueryString();
        Assert.Contains("ILIKE",sql,StringComparison.OrdinalIgnoreCase);
        Assert.Contains("WHERE",sql);
        Assert.Contains("LIMIT",sql);
        Assert.Contains("OFFSET",sql);
        Assert.Contains("Currency",sql);
        Assert.Contains("Status",sql);
    }

    private sealed class Clock:Daqeeqa.Application.Time.IClock
    {
        public DateTimeOffset UtcNow=>DateTimeOffset.UtcNow;
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AdminDirectoryFiltersAndPagesBeforeProjection(bool scoped)
    {
        using var db=Db();
        var directory=new PostgresAdminCatalogDirectory(db,new Daqeeqa.Infrastructure.Identity.PostgresStaffPermissionService(db));
        var sql=directory.MealQuery(scoped?Guid.NewGuid():null,scoped?Guid.NewGuid():null,"A%_",2,3).ToQueryString();
        Assert.Contains("ILIKE",sql,StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ORDER BY",sql);
        Assert.Contains("LIMIT",sql);
        Assert.Contains("OFFSET",sql);
        Assert.Contains("RestaurantId",sql);
        Assert.DoesNotContain("IsActive",sql);
    }
}
