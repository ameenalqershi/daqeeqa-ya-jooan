using Daqeeqa.Application.Time;
namespace Daqeeqa.Infrastructure.Time;
public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
