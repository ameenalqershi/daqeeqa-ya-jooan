using Daqeeqa.Application.Time;
using Daqeeqa.Infrastructure.Time;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace Daqeeqa.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool development)
    {
        var connection = DatabaseConfiguration.BuildConnectionString(configuration, development);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.AddDbContext<DaqeeqaDbContext>(options => options.UseNpgsql(connection));
        return services;
    }
}
