using Daqeeqa.Application.Time;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Daqeeqa.FoundationTests;
public sealed class InitialAdministratorProvisionerTests
{
    private sealed class Clock:IClock {public DateTimeOffset UtcNow=>DateTimeOffset.UtcNow;}
    [Fact]
    public async Task BootstrapIsDisabledByDefaultAndInvalidConfigFailsBeforeDatabaseAccess()
    {
        await using var db=new DaqeeqaDbContext(new DbContextOptionsBuilder<DaqeeqaDbContext>().Options);
        var disabled=new ConfigurationBuilder().Build();
        Assert.False(await new InitialAdministratorProvisioner(db,new Clock(),disabled).RunAsync(default));
        var incomplete=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["Identity:Bootstrap:Enabled"]="true",
            ["Identity:Bootstrap:Phone"]="not-a-phone"
        }).Build();
        Assert.False(await new InitialAdministratorProvisioner(db,new Clock(),incomplete).RunAsync(default));
    }
}
