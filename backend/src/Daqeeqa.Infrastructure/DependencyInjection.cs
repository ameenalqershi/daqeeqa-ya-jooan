using Daqeeqa.Application.Time;
using Daqeeqa.Infrastructure.Time;
using Microsoft.Extensions.DependencyInjection;
namespace Daqeeqa.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        return services;
    }
}
