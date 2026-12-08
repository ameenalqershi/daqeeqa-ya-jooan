using Daqeeqa.Domain.Identity;
using Daqeeqa.Infrastructure.Identity;

namespace Daqeeqa.FoundationTests;

public sealed class SessionTests
{
    private static readonly DateTimeOffset Now = new(2026,12,9,0,0,0,TimeSpan.Zero);
    private static Session Create(DateTimeOffset? expiry = null) => new(Guid.NewGuid(), AuthAudience.Customer, Guid.NewGuid(),
        new string('A',64), new string('B',64), Now, expiry ?? Now.AddDays(30));

    [Fact]
    public void AccessAndRefreshHaveDistinctLifetimesAndAudience()
    {
        var s = Create();
        Assert.True(s.CanAccess(AuthAudience.Customer, Now));
        Assert.False(s.CanAccess(AuthAudience.Admin, Now));
        Assert.False(s.CanAccess(AuthAudience.Customer, Now.AddMinutes(15)));
        Assert.True(s.CanRefresh(AuthAudience.Customer, Now.AddMinutes(15)));
        Assert.False(s.CanRefresh(AuthAudience.Customer, Now.AddDays(30)));
        Assert.False(s.CanRefresh(AuthAudience.Customer, Now.AddTicks(-1)));
    }

    [Fact]
    public void RotationAndRevocationInvalidateAccessAndRefresh()
    {
        var s = Create();
        s.Rotate(Now.AddSeconds(1));
        Assert.False(s.CanAccess(AuthAudience.Customer, Now.AddSeconds(1)));
        Assert.False(s.CanRefresh(AuthAudience.Customer, Now.AddSeconds(1)));
        Assert.Throws<InvalidOperationException>(() => s.Rotate(Now.AddSeconds(2)));
        var other = Create();
        other.Revoke(Now);
        other.Revoke(Now.AddSeconds(1));
        Assert.Equal(Now, other.RevokedAt);
        Assert.False(other.CanAccess(AuthAudience.Customer, Now));
    }

    [Fact]
    public void RotationCannotExtendFamilyExpiry()
    {
        var s = Create(Now.AddMinutes(1));
        Assert.Equal(Now.AddMinutes(1), s.AccessExpiresAt);
        Assert.Throws<ArgumentException>(() => Create(Now.AddDays(31)));
        Assert.Throws<ArgumentException>(() => Create(Now));
    }

    [Fact]
    public void TokensAreDistinctPurposeBoundAndStoredAsDigest()
    {
        var a = SessionTokenProtector.Generate(true);
        var r = SessionTokenProtector.Generate(false);
        Assert.NotEqual(a, SessionTokenProtector.Generate(true));
        Assert.NotNull(SessionTokenProtector.Digest(a, true));
        Assert.Null(SessionTokenProtector.Digest(a, false));
        Assert.Null(SessionTokenProtector.Digest(r, true));
        Assert.Null(SessionTokenProtector.Digest("r1.invalid", false));
        Assert.NotEqual(r, SessionTokenProtector.Digest(r, false));
        Assert.Equal(64, SessionTokenProtector.Digest(r, false)!.Length);
    }

    [Theory]
    [InlineData("Active","customer",AuthAudience.Customer,true)]
    [InlineData("Active","customer",AuthAudience.Admin,false)]
    [InlineData("Active","courier",AuthAudience.Customer,false)]
    [InlineData("Active","admin",AuthAudience.Admin,true)]
    [InlineData("Suspended","admin",AuthAudience.Admin,false)]
    [InlineData("Active","ADMIN",AuthAudience.Admin,false)]
    public void AudienceRequiresServerAssignedExactRole(string status,string role,AuthAudience audience,bool expected)
        => Assert.Equal(expected, AudiencePolicy.Allows(status,[role],audience));
}
