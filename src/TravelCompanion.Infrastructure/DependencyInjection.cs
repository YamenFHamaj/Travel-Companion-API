using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TravelCompanion.Infrastructure.Persistence;
using TravelCompanion.Application.Profiles;
using TravelCompanion.Infrastructure.Profiles;
using TravelCompanion.Application.Identity;
using TravelCompanion.Infrastructure.Identity;
using TravelCompanion.Application.Localization;
using TravelCompanion.Infrastructure.Localization;
using TravelCompanion.Application.ReferenceData;
using TravelCompanion.Infrastructure.ReferenceData;
using TravelCompanion.Application.Trips;
using TravelCompanion.Infrastructure.Trips;
using TravelCompanion.Application.Administration;
using TravelCompanion.Infrastructure.Administration;
using TravelCompanion.Application.BorderRisk;
using TravelCompanion.Infrastructure.BorderRisk;
using TravelCompanion.Application.Places;
using TravelCompanion.Infrastructure.Places;
using TravelCompanion.Application.Analytics;
using TravelCompanion.Infrastructure.Analytics;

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
        services.AddMemoryCache();
        var redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection)) services.AddStackExchangeRedisCache(options => options.Configuration = redisConnection);
        else services.AddDistributedMemoryCache();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ILocalizationService, LocalizationService>();
        services.AddScoped<IReferenceDataService, ReferenceDataService>();
        services.AddScoped<ITripService, TripService>();
        services.AddScoped<IActivityTracker, ActivityTracker>();
        services.AddScoped<IAdminMonitoringService, AdminMonitoringService>();
        services.AddScoped<IWorkerTelemetry, WorkerTelemetry>();
        services.AddScoped<IRouteRiskAssessmentService, RouteRiskAssessmentService>();
        services.AddScoped<ITravelRequirementsProvider, StoredTravelRequirementsProvider>();
        services.Configure<GoogleRoutesOptions>(configuration.GetSection(GoogleRoutesOptions.SectionName));
        services.AddHttpClient<IRouteProvider, GoogleRoutesProvider>(client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<IBorderCrossingDetectionService, BorderCrossingDetectionService>();
        services.AddHttpClient<IPlaceSource, WikidataPlaceSource>(client =>
        {
            // Wikimedia asks automated clients to identify themselves with a contact point.
            client.Timeout = TimeSpan.FromSeconds(60);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TravelCompanion/1.0 (+https://github.com/YamenFHamaj/Travel-Companion-API)");
        });
        services.Configure<OverpassOptions>(configuration.GetSection(OverpassOptions.SectionName));
        services.AddHttpClient<IMapDataSource, OverpassClient>(client =>
        {
            // Each server gets its own shorter timeout inside the client; this bounds the whole mirror chain.
            client.Timeout = TimeSpan.FromSeconds(150);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TravelCompanion/1.0 (+https://github.com/YamenFHamaj/Travel-Companion-API)");
        });
        services.AddScoped<INearbyServicesFinder, NearbyServicesFinder>();
        services.AddScoped<IPlaceCatalog, PlaceCatalogService>();
        services.AddHttpClient("exchange-rates", client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddHttpClient("country-reference", client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddHttpClient("wikidata-names", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(90);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TravelCompanion/1.0 (+https://github.com/YamenFHamaj/Travel-Companion-API)");
        });
        services.AddHttpClient("visa-requirements", client => client.Timeout = TimeSpan.FromSeconds(45));
        services.Configure<EmailSettings>(configuration.GetSection(EmailSettings.SectionName));
        services.AddHttpClient<IEmailSender, ResendEmailSender>(client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddHostedService<ExchangeRateRefreshWorker>();
        services.AddHostedService<CityReferenceRefreshWorker>();
        services.AddHostedService<TravelGuideReferenceRefreshWorker>();
        services.AddHostedService<VisaRequirementReferenceRefreshWorker>();
        services.AddHostedService<CountryPriceLevelRefreshWorker>();
        services.AddHttpClient<ITravelAdvisoryService, TravelAdvisoryService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TravelCompanion/1.0 (+https://github.com/YamenFHamaj/Travel-Companion-API)");
        });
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
