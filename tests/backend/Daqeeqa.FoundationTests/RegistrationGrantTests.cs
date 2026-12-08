using Daqeeqa.Domain.Identity;
namespace Daqeeqa.FoundationTests;

public sealed class RegistrationGrantTests
{
    private static readonly DateTimeOffset Now = new(2026,12,9,0,0,0,TimeSpan.Zero);
    private static OtpChallenge Challenge(AuthAudience audience) =>
        new(Guid.NewGuid(),"+967777123456",audience,new string('A',64),Now);
    [Fact]
    public void GrantRequiresSuccessfulCustomerVerification()
    {
        var c = Challenge(AuthAudience.Customer);
        Assert.Throws<InvalidOperationException>(() => c.GrantRegistration(new string('B',64),Now));
        c.Invalidate(Now);
        Assert.Throws<InvalidOperationException>(() => c.GrantRegistration(new string('B',64),Now));
        var staff = Challenge(AuthAudience.Admin);
        staff.Verify(true,Now);
        Assert.Throws<InvalidOperationException>(() => staff.GrantRegistration(new string('B',64),Now));
    }

    [Fact]
    public void GrantExpiresAndIsConsumedOnlyOnce()
    {
        var c = Challenge(AuthAudience.Customer);
        Assert.Equal(OtpOutcome.Verified,c.Verify(true,Now));
        c.GrantRegistration(new string('B',64),Now);
        Assert.False(c.TryConsumeRegistration(Now.AddTicks(-1)));
        Assert.False(c.TryConsumeRegistration(Now.AddMinutes(10)));
        Assert.True(c.TryConsumeRegistration(Now.AddMinutes(1)));
        Assert.False(c.TryConsumeRegistration(Now.AddMinutes(2)));
        Assert.Throws<InvalidOperationException>(() => c.GrantRegistration(new string('C',64),Now));
    }
}
