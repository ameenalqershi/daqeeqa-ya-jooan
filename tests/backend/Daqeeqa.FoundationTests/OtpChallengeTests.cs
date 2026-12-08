using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;

namespace Daqeeqa.FoundationTests;

public sealed class OtpChallengeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);
    private static HmacOtpCodeProtector Protector() => new(Enumerable.Repeat((byte)42, 32).ToArray());
    private static OtpChallenge Challenge(AuthAudience audience = AuthAudience.Customer)
    {
        var id = Guid.NewGuid();
        const string phone = "+967777123456";
        return new(id, phone, audience, Protector().Digest(id, phone, audience, "012345"), Now);
    }

    [Theory]
    [InlineData("777123456")]
    [InlineData("+967 777-123456")]
    [InlineData("00967777123456")]
    [InlineData("٧٧٧١٢٣٤٥٦")]
    public void PhoneNormalization(string input)
    {
        Assert.True(YemenPhone.TryNormalize(input, out var phone));
        Assert.Equal("+967777123456", phone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("+966777123456")]
    [InlineData("77712345")]
    [InlineData("677123456")]
    [InlineData("77712345a")]
    public void RejectsInvalidPhone(string? input) => Assert.False(YemenPhone.TryNormalize(input, out _));

    [Fact]
    public void CorrectCodeIsSingleUse()
    {
        var c = Challenge();
        Assert.True(Protector().Matches(c, "012345"));
        Assert.Equal(OtpOutcome.Verified, c.Verify(true, Now));
        Assert.Equal(OtpOutcome.Consumed, c.Verify(true, Now.AddSeconds(1)));
    }

    [Fact]
    public void ExactExpiryAndClockRegressionFailClosed()
    {
        Assert.Equal(OtpOutcome.Expired, Challenge().Verify(true, Now.AddMinutes(5)));
        Assert.Equal(OtpOutcome.Expired, Challenge().Verify(true, Now.AddSeconds(-1)));
    }

    [Fact]
    public void AttemptLimitCannotBeBypassedByCorrectCode()
    {
        var c = Challenge();
        for (int i = 0; i < 4; i++) Assert.Equal(OtpOutcome.Invalid, c.Verify(false, Now));
        Assert.Equal(OtpOutcome.Exhausted, c.Verify(false, Now));
        Assert.Equal(OtpOutcome.Exhausted, c.Verify(true, Now));
        Assert.Equal(5, c.FailedAttempts);
    }

    [Fact]
    public void ResendCooldownAndInvalidation()
    {
        var c = Challenge();
        Assert.False(c.CanResend(Now.AddSeconds(59)));
        Assert.True(c.CanResend(Now.AddSeconds(60)));
        c.Invalidate(Now.AddSeconds(60));
        Assert.Equal(OtpOutcome.Consumed, c.Verify(true, Now.AddSeconds(61)));
    }

    [Fact]
    public void DigestBindsPhoneAudienceChallengeAndCode()
    {
        var c = Challenge();
        var p = Protector();
        Assert.False(p.Matches(c, "012346"));
        Assert.False(p.Matches(c, "abcdef"));
        Assert.NotEqual(c.CodeDigest, p.Digest(c.Id, c.Phone, AuthAudience.Admin, "012345"));
        Assert.NotEqual(c.CodeDigest, p.Digest(c.Id, "+967777123457", c.Audience, "012345"));
        Assert.NotEqual(c.CodeDigest, p.Digest(Guid.NewGuid(), c.Phone, c.Audience, "012345"));
        Assert.Throws<ArgumentException>(() => new HmacOtpCodeProtector(new byte[31]));
        Assert.Matches("^[0-9]{6}$", p.GenerateCode());
    }
}
