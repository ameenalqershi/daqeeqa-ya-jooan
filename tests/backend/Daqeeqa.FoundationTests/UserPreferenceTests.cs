using Daqeeqa.Domain.Identity;
namespace Daqeeqa.FoundationTests;

public sealed class UserPreferenceTests
{
    [Theory]
    [InlineData(AuthAudience.Customer,"ar",null,true)]
    [InlineData(AuthAudience.Customer,"ar",true,false)]
    [InlineData(AuthAudience.Courier,"ar",null,false)]
    [InlineData(AuthAudience.Courier,"ar",false,true)]
    [InlineData(AuthAudience.Courier,"ar",true,true)]
    [InlineData(AuthAudience.Admin,"ar",null,false)]
    [InlineData(AuthAudience.Customer,"en",null,false)]
    public void PreferenceFieldsRespectApplicationScope(AuthAudience audience,string language,bool? location,bool expected)
        =>Assert.Equal(expected,UserPreference.IsValid(audience,language,location));

    [Fact]
    public void InvalidUpdateDoesNotChangeExistingPreferences()
    {
        var p=new UserPreference(Guid.NewGuid(),AuthAudience.Customer);
        Assert.True(p.TryUpdate("ar",false,true,null));
        Assert.False(p.TryUpdate("en",true,false,true));
        Assert.Equal("ar",p.Language);
        Assert.False(p.NotificationsEnabled);
        Assert.True(p.ReduceMotion);
        Assert.Null(p.LocationEnabled);
    }
}
