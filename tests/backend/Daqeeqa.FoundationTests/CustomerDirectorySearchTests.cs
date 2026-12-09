using Daqeeqa.Application.Identity;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;
public sealed class CustomerDirectorySearchTests
{
    [Theory]
    [InlineData(" محمد أحمد ","محمد أحمد")]
    [InlineData("a%_","a%_")]
    public void ValidNamesAreTrimmed(string input,string expected)
    {
        Assert.True(CustomerDirectorySearchRules.TryNormalize(input,out var term));
        Assert.Equal(expected,term);
    }

    [Fact]
    public void InvalidSearchInputsAreRejected()
    {
        foreach(var input in new string?[]{null,""," ","a\nb",new string('x',101)})
            Assert.False(CustomerDirectorySearchRules.TryNormalize(input,out _));
        Assert.Equal(@"%a\%\_\\b%",CustomerDirectorySearchRules.LiteralPattern(@"a%_\b"));
    }

    [Fact]
    public void QueryTranslatesCustomerScopeLiteralSearchAndPagination()
    {
        using var db=new DaqeeqaDbContext(new DbContextOptionsBuilder<DaqeeqaDbContext>()
            .UseNpgsql("Host=localhost;Database=synthetic;Username=synthetic").Options);
        var service=new PostgresCustomerDirectorySearch(db,new PostgresStaffPermissionService(db));
        var sql=service.Query("محمد%_",2,3).ToQueryString();
        Assert.Contains("ILIKE",sql,StringComparison.OrdinalIgnoreCase);
        Assert.Contains("customer",sql);
        Assert.Contains("LIMIT",sql);
        Assert.Contains("OFFSET",sql);
        Assert.Contains("ORDER BY",sql);
    }
}
