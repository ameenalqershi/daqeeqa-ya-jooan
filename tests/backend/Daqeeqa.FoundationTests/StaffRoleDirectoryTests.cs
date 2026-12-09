using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;

public sealed class StaffRoleDirectoryTests
{
    [Fact]
    public void PageQueryFiltersStaffBeforePagination()
    {
        using var db=new DaqeeqaDbContext(new DbContextOptionsBuilder<DaqeeqaDbContext>()
            .UseNpgsql("Host=localhost;Database=synthetic;Username=synthetic").Options);
        var sql=new PostgresStaffRoleDirectory(db,new PostgresStaffPermissionService(db)).PageQuery(2,3).ToQueryString();
        Assert.Contains("admin",sql);
        Assert.Contains("ORDER BY",sql);
        Assert.Contains("LIMIT",sql);
        Assert.Contains("OFFSET",sql);
    }
}
