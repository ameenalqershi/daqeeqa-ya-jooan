using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Operations;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Daqeeqa.FoundationTests;

[Trait("Category","PostgresOtp")]
public sealed class PostgresInitialAdministratorTests
{
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }

    private static DaqeeqaDbContext Db()
    {
        var value=Environment.GetEnvironmentVariable("DAQEEQA_BOOTSTRAP_TEST_DB")
            ?? throw new InvalidOperationException("Dedicated disposable bootstrap test database required.");
        var connection=new Npgsql.NpgsqlConnectionStringBuilder(value);
        if(connection.Database!="bootstrap_ci"||connection.Host!="localhost"||connection.Port!=5433)
            throw new InvalidOperationException("Bootstrap test requires the isolated local CI database.");
        return new(new DbContextOptionsBuilder<DaqeeqaDbContext>().UseNpgsql(value).Options);
    }

    [Fact]
    public async Task FirstInitializationIsUniqueAuditedAndCannotBeRepeated()
    {
        await using(var db=Db())
        {
            await db.Database.MigrateAsync();
            Assert.Empty(await db.Set<User>().ToListAsync());
        }

        var configuration=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["Identity:Bootstrap:Enabled"]="true",
            ["Identity:Bootstrap:Phone"]="777000001",
            ["Identity:Bootstrap:Name"]="Synthetic bootstrap fixture",
            ["Identity:Bootstrap:Password"]="Synthetic-test-only-credential"
        }).Build();

        async Task<bool> Initialize()
        {
            await using var db=Db();
            return await new InitialAdministratorProvisioner(db,new Clock(),configuration).RunAsync(default);
        }

        var results=await Task.WhenAll(Initialize(),Initialize());
        Assert.Single(results,x=>x);
        Assert.Single(results,x=>!x);

        await using(var db=Db())
        {
            var user=Assert.Single(await db.Set<User>().ToListAsync());
            Assert.Equal("Active",user.Status);
            Assert.True(StaffPasswordProtector.Verify("Synthetic-test-only-credential",user.StaffPasswordHash));
            Assert.True(await new PostgresStaffPermissionService(db).AllowsAsync(user.Id,StaffPermission.ManageStaff,default));
            var audit=Assert.Single(await db.Set<AuditEntry>().Where(x=>x.Action=="administrator.bootstrap").ToListAsync());
            Assert.Equal(user.Id,audit.TargetId);
            Assert.Null(audit.ActorId);
        }
        Assert.False(await Initialize());
    }
}
