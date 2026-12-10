using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TravelCompanion.Infrastructure.Persistence;
using TravelCompanion.Application.Profiles;
using TravelCompanion.Infrastructure.Profiles;
using TravelCompanion.Application.Identity;
using TravelCompanion.Infrastructure.Identity;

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
        var authSection = configuration.GetSection(AuthSettings.SectionName);
        var authSettings = new AuthSettings
        {
            ExposeDevelopmentCodes = bool.TryParse(authSection["ExposeDevelopmentCodes"], out var exposeDevelopmentCodes) && exposeDevelopmentCodes,
            RefreshTokenDays = int.TryParse(authSection["RefreshTokenDays"], out var refreshTokenDays) ? refreshTokenDays : 30,
            VerificationCodeMinutes = int.TryParse(authSection["VerificationCodeMinutes"], out var verificationCodeMinutes) ? verificationCodeMinutes : 10
        };
        services.AddSingleton<IOptions<AuthSettings>>(Options.Create(authSettings));
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }
}
