using Daqeeqa.Domain;
using Daqeeqa.Application.Time;
using Daqeeqa.Infrastructure.Time;
using Xunit;

namespace Daqeeqa.FoundationTests;
public sealed class FoundationTests
{
    [Fact]
    public void DomainDoesNotReferenceOuterLayers()
    {
        Assert.DoesNotContain(typeof(DomainAssembly).Assembly.GetReferencedAssemblies(),
            reference => reference.Name?.StartsWith("Daqeeqa.", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void ApplicationDoesNotReferenceInfrastructureOrApi()
    {
        Assert.DoesNotContain(typeof(IClock).Assembly.GetReferencedAssemblies(),
            reference => reference.Name is "Daqeeqa.Infrastructure" or "Daqeeqa.Api");
    }

    [Fact]
    public void ClockUsesInjectedTimeProvider()
    {
        var instant = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(instant, new SystemClock(new FixedTimeProvider(instant)).UtcNow);
    }

    private sealed class FixedTimeProvider(DateTimeOffset instant) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instant;
    }
}
