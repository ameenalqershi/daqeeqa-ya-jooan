using Daqeeqa.Application.Identity;
using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Daqeeqa.FoundationTests;

[Trait("Category", "PostgresOtp")]
[Collection("PostgreSQL authentication database")]
public sealed class PostgresOtpTests
{
    private static DaqeeqaDbContext CreateDb() => new(new DbContextOptionsBuilder<DaqeeqaDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("DAQEEQA_OTP_TEST_DB")
            ?? throw new InvalidOperationException("Disposable OTP database required.")).Options);
    private static readonly HmacOtpCodeProtector Protector = new(Enumerable.Repeat((byte)42, 32).ToArray());

    [Fact]
    public async Task ConcurrentIssueAndVerifyAreSingleWinnerAndAudienceBound()
    {
        await using var setup = CreateDb();
        await setup.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var phone = "+9677" + System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000000).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
        OtpChallenge Make(DateTimeOffset time)
        {
            var id = Guid.NewGuid();
            return new(id, phone, AuthAudience.Customer, Protector.Digest(id, phone, AuthAudience.Customer, "012345"), time);
        }
        async Task<OtpIssueStatus> Issue(OtpChallenge c)
        {
            await using var db = CreateDb();
            return await new PostgresOtpChallengeStore(db, Protector).IssueAsync(c, default);
        }
        async Task<OtpOutcome> Verify(Guid id, AuthAudience audience, string code, DateTimeOffset time)
        {
            await using var db = CreateDb();
            return await new PostgresOtpChallengeStore(db, Protector).VerifyAsync(id, phone, audience, code, time, default);
        }
        var a = Make(now);
        var b = Make(now);
        var issued = await Task.WhenAll(Issue(a), Issue(b));
        Assert.Single(issued, x => x == OtpIssueStatus.Issued);
        Assert.Single(issued, x => x == OtpIssueStatus.RateLimited);
        var winner = issued[0] == OtpIssueStatus.Issued ? a : b;
        Assert.Equal(OtpOutcome.Invalid, await Verify(winner.Id, AuthAudience.Admin, "012345", now));
        var next = Make(now.AddSeconds(60));
        Assert.Equal(OtpIssueStatus.Issued, await Issue(next));
        Assert.Equal(OtpOutcome.Consumed, await Verify(winner.Id, AuthAudience.Customer, "012345", now.AddSeconds(61)));
        var verified = await Task.WhenAll(Verify(next.Id, AuthAudience.Customer, "012345", now.AddSeconds(61)),
            Verify(next.Id, AuthAudience.Customer, "012345", now.AddSeconds(61)));
        Assert.Single(verified, x => x == OtpOutcome.Verified);
        Assert.Single(verified, x => x == OtpOutcome.Consumed);
        for (var i = 2; i < 5; i++) Assert.Equal(OtpIssueStatus.Issued, await Issue(Make(now.AddMinutes(i))));
        Assert.Equal(OtpIssueStatus.RateLimited, await Issue(Make(now.AddMinutes(5))));
    }
}
