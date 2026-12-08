using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;
namespace Daqeeqa.FoundationTests;

public sealed class ApiContractTests
{
    private sealed class Factory : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Host"] = "localhost", ["Database:Name"] = "synthetic", ["Database:User"] = "synthetic",
                ["Database:Password"] = "design-only"
            }));
            return base.CreateHost(builder);
        }
    }

    [Fact]
    public async Task PublishedContractMatchesImplementedSystemInfo()
    {
        await using var factory = new Factory();
        using var client = factory.CreateClient();
        using var spec = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = spec.RootElement;
        Assert.Equal("3.0.3", root.GetProperty("openapi").GetString());
        var path = Assert.Single(root.GetProperty("paths").EnumerateObject());
        Assert.Equal("/api/v1/system/info", path.Name);
        using var response = await client.GetAsync(path.Name);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var schema = root.GetProperty("components").GetProperty("schemas").GetProperty("SystemInfo");
        var expected = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).Order().ToArray();
        Assert.Equal(expected, payload.RootElement.EnumerateObject().Select(e => e.Name).Order().ToArray());
        foreach (var p in schema.GetProperty("properties").EnumerateObject())
            Assert.Contains(payload.RootElement.GetProperty(p.Name).GetString(), p.Value.GetProperty("enum").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact]
    public async Task UnknownRouteUsesProblemContract()
    {
        await using var factory = new Factory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/missing");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("http_404", payload.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(payload.RootElement.GetProperty("traceId").GetString()));
        Assert.Equal(JsonValueKind.Object, payload.RootElement.GetProperty("errors").ValueKind);
    }
}
