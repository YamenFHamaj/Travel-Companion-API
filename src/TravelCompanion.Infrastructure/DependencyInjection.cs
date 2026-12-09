using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TravelCompanion.Infrastructure.Persistence;
using TravelCompanion.Application.Profiles;
using TravelCompanion.Infrastructure.Profiles;

namespace TravelCompanion.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("TravelCompanion");

        services.AddDbContext<AppDbContext>(options =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, postgres => postgres.EnableRetryOnFailure());
            }
        });
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddScoped<IProfileService, ProfileService>();

        return services;
    }
}
