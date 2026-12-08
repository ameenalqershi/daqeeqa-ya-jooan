using Daqeeqa.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace Daqeeqa.FoundationTests;

public sealed class DatabaseConfigurationTests
{
    private static IConfiguration Configuration(string? password = "synthetic;password=with spaces", string? ssl = null, string? port = null)
        => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Host"] = "localhost", ["Database:Name"] = "test", ["Database:User"] = "test",
            ["Database:Password"] = password, ["Database:SslMode"] = ssl, ["Database:Port"] = port
        }).Build();

    [Fact]
    public void PasswordIsEscapedAndRoundTrips()
    {
        var value = new NpgsqlConnectionStringBuilder(DatabaseConfiguration.BuildConnectionString(Configuration(), true));
        Assert.Equal("synthetic;password=with spaces", value.Password);
        Assert.False(value.IncludeErrorDetail);
        Assert.False(value.PersistSecurityInfo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingPasswordFailsClosed(string? password)
        => Assert.Throws<InvalidOperationException>(() => DatabaseConfiguration.BuildConnectionString(Configuration(password), true));

    [Theory]
    [InlineData("Disable")]
    [InlineData("Require")]
    [InlineData("VerifyCA")]
    [InlineData("Invalid")]
    public void ProductionRejectsWeakOrInvalidTls(string ssl)
        => Assert.Throws<InvalidOperationException>(() => DatabaseConfiguration.BuildConnectionString(Configuration(ssl: ssl), false));

    [Fact]
    public void ProductionDefaultsToVerifyFull()
        => Assert.Equal(SslMode.VerifyFull, new NpgsqlConnectionStringBuilder(DatabaseConfiguration.BuildConnectionString(Configuration(), false)).SslMode);

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("abc")]
    public void InvalidPortRejected(string port)
        => Assert.Throws<InvalidOperationException>(() => DatabaseConfiguration.BuildConnectionString(Configuration(port: port), true));
}
