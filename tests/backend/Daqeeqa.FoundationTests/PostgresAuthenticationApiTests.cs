using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Daqeeqa.Application.Identity;
using Daqeeqa.Application.Time;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Daqeeqa.FoundationTests;

[Trait("Category", "PostgresOtp")]
[Collection("PostgreSQL authentication database")]
public sealed class PostgresAuthenticationApiTests
{
    private static string Connection => Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB")
        ?? throw new InvalidOperationException("Disposable OTP database required.");
    private static DaqeeqaDbContext Db() => new(new DbContextOptionsBuilder<DaqeeqaDbContext>().UseNpgsql(Connection).Options);
    private static string Phone() => "+9677" + RandomNumberGenerator.GetInt32(100000000)
        .ToString("D8", System.Globalization.CultureInfo.InvariantCulture);

    private sealed class TestClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
    }
    private sealed class CaptureDelivery : IOtpDelivery
    {
        private readonly ConcurrentDictionary<(string, AuthAudience), string> codes = new();
        public Task SendAsync(string phone, AuthAudience audience, string code, CancellationToken cancellationToken)
        {
            codes[(phone, audience)] = code;
            return Task.CompletedTask;
        }
        public string Read(string phone, AuthAudience audience) => codes[(phone, audience)];
    }
    private sealed class Factory : WebApplicationFactory<Program>
    {
        public TestClock Clock { get; } = new();
        public CaptureDelivery Delivery { get; } = new();
        private readonly string key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        protected override IHost CreateHost(IHostBuilder builder)
        {
            var c = new NpgsqlConnectionStringBuilder(Connection);
            builder.UseEnvironment("Development");
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Database:Host"] = c.Host, ["Database:Port"] = c.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Database:Name"] = c.Database, ["Database:User"] = c.Username, ["Database:Password"] = c.Password,
                ["Authentication:OtpHmacKey"] = key
            }));
            return base.CreateHost(builder);
        }
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IOtpDelivery>();
            services.AddSingleton<IOtpDelivery>(Delivery);
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }
    private static Task<HttpResponseMessage> Post(HttpClient c, string route, object payload)
        => c.PostAsJsonAsync("/api/v1/auth/" + route, payload);
    private static async Task<T> Ok<T>(Task<HttpResponseMessage> task) where T : class
    {
        using var r = await task;
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(r.Headers.CacheControl?.NoStore);
        return Assert.IsType<T>(await r.Content.ReadFromJsonAsync<T>());
    }
    private static async Task Error(Task<HttpResponseMessage> task, HttpStatusCode status, string? code = null)
    {
        using var r = await task;
        Assert.Equal(status, r.StatusCode);
        if (code is not null)
        {
            using var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task CustomerRegistersRotatesAndLogsOutThroughRealHttpAndPostgres()
    {
        await using (var db = Db()) await db.Database.MigrateAsync();
        await using var factory = new Factory();
        using var c = factory.CreateClient();
        var phone = Phone();
        var challenge = await Ok<ChallengeResult>(Post(c, "customer/otp/request", new { phone }));
        var code = factory.Delivery.Read(phone, AuthAudience.Customer);
        await Error(Post(c, "customer/otp/request", new { phone }), HttpStatusCode.TooManyRequests, "rate_limited");
        await Error(Post(c, "staff/mfa/verify", new { challengeId = challenge.ChallengeId, code, audience = "admin" }), HttpStatusCode.Unauthorized, "invalid_otp");
        var wrong = code == "000000" ? "111111" : "000000";
        await Error(Post(c, "customer/otp/verify", new { challengeId = challenge.ChallengeId, code = wrong }), HttpStatusCode.Unauthorized, "invalid_otp");
        var verified = await Ok<VerificationResult>(Post(c, "customer/otp/verify", new { challengeId = challenge.ChallengeId, code }));
        Assert.Null(verified.Session);
        var registrationToken = Assert.IsType<string>(verified.RegistrationToken);
        await Error(Post(c, "customer/otp/verify", new { challengeId = challenge.ChallengeId, code }), HttpStatusCode.Unauthorized, "invalid_otp");
        await Error(Post(c, "customer/register", new { registrationToken, phone, name = "Synthetic", role = "admin" }), HttpStatusCode.BadRequest);
        var tokens = await Ok<SessionTokens>(Post(c, "customer/register", new { registrationToken, phone, name = "Synthetic", email = (string?)null }));
        await Error(Post(c, "customer/register", new { registrationToken, phone, name = "Synthetic", email = (string?)null }), HttpStatusCode.BadRequest, "invalid_registration");
        c.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);
        var profile = await Ok<OwnProfile>(c.GetAsync("/api/v1/me"));
        Assert.Equal(phone, profile.Phone);
        await Error(c.GetAsync("/api/v1/admin/customers"), HttpStatusCode.Unauthorized);
        await Error(Post(c, "refresh", new { refreshToken = tokens.RefreshToken, audience = "admin" }), HttpStatusCode.Unauthorized, "invalid_session");
        var rotated = await Ok<SessionTokens>(Post(c, "refresh", new { refreshToken = tokens.RefreshToken, audience = "customer" }));
        await Error(c.GetAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        c.DefaultRequestHeaders.Authorization = new("Bearer", rotated.AccessToken);
        Assert.Equal(profile.Id, (await Ok<OwnProfile>(c.GetAsync("/api/v1/me"))).Id);
        await Error(Post(c, "refresh", new { refreshToken = tokens.RefreshToken, audience = "customer" }), HttpStatusCode.Unauthorized, "invalid_session");
        await Error(c.GetAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        factory.Clock.UtcNow = factory.Clock.UtcNow.AddMinutes(1);
        var login = await Ok<ChallengeResult>(Post(c, "customer/otp/request", new { phone }));
        var loginResult = await Ok<VerificationResult>(Post(c, "customer/otp/verify", new { challengeId = login.ChallengeId, code = factory.Delivery.Read(phone, AuthAudience.Customer) }));
        var fresh = Assert.IsType<SessionTokens>(loginResult.Session);
        c.DefaultRequestHeaders.Authorization = new("Bearer", fresh.AccessToken);
        Assert.Equal(profile.Id, (await Ok<OwnProfile>(c.GetAsync("/api/v1/me"))).Id);
        await Ok<Daqeeqa.Api.Contracts.V1.LogoutResponse>(Post(c, "logout", new { refreshToken = fresh.RefreshToken, audience = "customer" }));
        await Error(c.GetAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        await using var check = Db();
        Assert.False(await check.Set<Session>().AnyAsync(s => s.TokenHash == fresh.RefreshToken || s.AccessTokenHash == fresh.AccessToken));
        Assert.Equal("customer", await (from m in check.Set<UserRole>() join r in check.Set<Role>() on m.RoleId equals r.Id where m.UserId == profile.Id select r.Code).SingleAsync());
    }

    [Fact]
    public async Task ExpiredCodeCannotCreateRegistrationGrant()
    {
        await using (var db = Db()) await db.Database.MigrateAsync();
        await using var factory = new Factory();
        using var c = factory.CreateClient();
        var phone = Phone();
        var challenge = await Ok<ChallengeResult>(Post(c, "customer/otp/request", new { phone }));
        factory.Clock.UtcNow = challenge.ExpiresAt.AddSeconds(1);
        await Error(Post(c, "customer/otp/verify", new { challengeId = challenge.ChallengeId, code = factory.Delivery.Read(phone, AuthAudience.Customer) }), HttpStatusCode.Unauthorized, "invalid_otp");
        await using var check = Db();
        Assert.False(await check.Set<User>().AnyAsync(u => u.Phone == phone));
    }

    [Theory]
    [InlineData("admin", AuthAudience.Admin)]
    [InlineData("courier", AuthAudience.Courier)]
    public async Task StaffPasswordAndMfaAreBoundToAudience(string audience, AuthAudience authAudience)
    {
        var phone = Phone();
        var credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        Guid id;
        await using (var db = Db())
        {
            await db.Database.MigrateAsync();
            var role = await db.Set<Role>().SingleOrDefaultAsync(r => r.Code == audience);
            if (role is null) { role = new Role { Code = audience, Name = audience }; db.Add(role); }
            var user = new User { Phone = phone, Name = "Synthetic staff", Status = "Active", CreatedAt = DateTimeOffset.UtcNow };
            user.SetStaffPasswordHash(StaffPasswordProtector.Hash(credential));
            db.Add(user); db.Add(new UserRole { UserId = user.Id, RoleId = role.Id, AssignedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            id = user.Id;
        }
        await using var factory = new Factory();
        using var c = factory.CreateClient();
        await Error(Post(c, "staff/login", new { identifier = phone, password = credential, audience = "customer" }), HttpStatusCode.Unauthorized, "invalid_credentials");
        var challenge = await Ok<ChallengeResult>(Post(c, "staff/login", new { identifier = phone, password = credential, audience }));
        var code = factory.Delivery.Read(phone, authAudience);
        await Error(Post(c, "staff/mfa/verify", new { challengeId = challenge.ChallengeId, code, audience = audience == "admin" ? "courier" : "admin" }), HttpStatusCode.Unauthorized, "invalid_otp");
        var verified = await Ok<VerificationResult>(Post(c, "staff/mfa/verify", new { challengeId = challenge.ChallengeId, code, audience }));
        Assert.Null(verified.RegistrationToken);
        var tokens = Assert.IsType<SessionTokens>(verified.Session);
        c.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);
        Assert.Equal(id, (await Ok<OwnProfile>(c.GetAsync("/api/v1/me"))).Id);
        await Error(Post(c, "refresh", new { refreshToken = tokens.RefreshToken, audience = "customer" }), HttpStatusCode.Unauthorized, "invalid_session");
        await Error(Post(c, "staff/mfa/verify", new { challengeId = challenge.ChallengeId, code, audience }), HttpStatusCode.Unauthorized, "invalid_otp");
    }
}
