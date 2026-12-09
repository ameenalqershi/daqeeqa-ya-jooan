using Daqeeqa.Application.Identity;
using Daqeeqa.Infrastructure.Identity;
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
        services.AddScoped<ISessionService, PostgresSessionService>();
        services.AddScoped<Daqeeqa.Application.Catalog.ICatalogReader,Daqeeqa.Infrastructure.Catalog.PostgresCatalogReader>();
        services.AddScoped<Daqeeqa.Application.Catalog.ICustomerCatalogReader,Daqeeqa.Infrastructure.Catalog.PostgresCustomerCatalogReader>();
        services.AddScoped<Daqeeqa.Application.Catalog.ICatalogAdministration,Daqeeqa.Infrastructure.Catalog.PostgresCatalogAdministration>();
        services.AddScoped<Daqeeqa.Application.Catalog.IMealAdministration,Daqeeqa.Infrastructure.Catalog.PostgresMealAdministration>();
        services.AddScoped<Daqeeqa.Application.Catalog.IAdminCatalogDirectory,Daqeeqa.Infrastructure.Catalog.PostgresAdminCatalogDirectory>();
        services.AddScoped<IProfileService, PostgresProfileService>();
        services.AddScoped<IUserPreferences, PostgresUserPreferences>();
        services.AddScoped<ICourierOwnProfile, PostgresCourierOwnProfile>();
        services.AddScoped<IStaffPermissionService, PostgresStaffPermissionService>();
        services.AddScoped<IAccountAdministration, PostgresAccountAdministration>();
        services.AddScoped<IPendingCourierRestoration, PostgresAccountAdministration>();
        services.AddScoped<IAccountDirectoryDetails, PostgresAccountDirectoryDetails>();
        services.AddScoped<IStaffRoleDirectory, PostgresStaffRoleDirectory>();
        services.AddScoped<ICustomerDirectorySearch, PostgresCustomerDirectorySearch>();
        services.AddScoped<IStaffProvisioning, PostgresStaffProvisioning>();
        services.AddScoped<ICourierReview, PostgresCourierReview>();
        services.AddScoped<ICourierEnrollment, PostgresCourierEnrollment>();
        services.AddSingleton<IOtpCodeProtector>(_ => new HmacOtpCodeProtector(AuthConfiguration.GetOtpKey(configuration)
            ?? throw new InvalidOperationException("OTP key is not configured.")));
        services.AddScoped<IOtpChallengeStore, PostgresOtpChallengeStore>();
        services.AddHttpClient<IOtpDelivery, HttpOtpDelivery>(c => c.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IStaffLoginThrottle, PostgresStaffLoginThrottle>();
        services.AddScoped<IAuthenticationFlow, PostgresAuthenticationFlow>();
        return services;
    }
}
