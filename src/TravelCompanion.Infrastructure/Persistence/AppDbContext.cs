using Microsoft.EntityFrameworkCore;
using TravelCompanion.Domain.Profiles;
using TravelCompanion.Domain.Identity;
using TravelCompanion.Domain.Localization;
using TravelCompanion.Domain.Places;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Domain.Trips;
using TravelCompanion.Domain.Administration;
using TravelCompanion.Domain.BorderRisk;
using TravelCompanion.Domain.Analytics;

namespace TravelCompanion.Infrastructure.Persistence;

/// <summary>
/// Database boundary for the modular monolith.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<ProfilePreference> ProfilePreferences => Set<ProfilePreference>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuthToken> AuthTokens => Set<AuthToken>();
    public DbSet<VerificationCode> VerificationCodes => Set<VerificationCode>();
    public DbSet<LocalizationLanguage> LocalizationLanguages => Set<LocalizationLanguage>();
    public DbSet<LocalizationResource> LocalizationResources => Set<LocalizationResource>();
    public DbSet<LocalizationVersion> LocalizationVersions => Set<LocalizationVersion>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<TravelAdvisory> TravelAdvisories => Set<TravelAdvisory>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<CountryTravelGuide> CountryTravelGuides => Set<CountryTravelGuide>();
    public DbSet<VisaRequirement> VisaRequirements => Set<VisaRequirement>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<TripDestination> TripDestinations => Set<TripDestination>();
    public DbSet<WorkerInstance> WorkerInstances => Set<WorkerInstance>();
    public DbSet<WorkerHeartbeat> WorkerHeartbeats => Set<WorkerHeartbeat>();
    public DbSet<ReferenceRefreshJob> ReferenceRefreshJobs => Set<ReferenceRefreshJob>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();
    public DbSet<RouteBorderAssessment> RouteBorderAssessments => Set<RouteBorderAssessment>();
    public DbSet<RouteAlert> RouteAlerts => Set<RouteAlert>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<PlaceArea> PlaceAreas => Set<PlaceArea>();
    public DbSet<MapAmenity> MapAmenities => Set<MapAmenity>();
    public DbSet<MapAmenityTile> MapAmenityTiles => Set<MapAmenityTile>();
    public DbSet<ActivityEvent> ActivityEvents => Set<ActivityEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Profile>(entity =>
        {
            entity.ToTable("profiles");
            entity.HasKey(profile => profile.Id);
            entity.Property(profile => profile.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(profile => profile.LastName).HasMaxLength(100).IsRequired();
            entity.Property(profile => profile.CountryOfResidenceCode).HasMaxLength(2).IsRequired();
            entity.Property(profile => profile.NationalityCode).HasMaxLength(2).IsRequired();
            entity.Property(profile => profile.PreferredLanguage).HasMaxLength(10).IsRequired();
            entity.Property(profile => profile.PreferredCurrency).HasMaxLength(3).IsRequired();
            entity.Property(profile => profile.TimeFormat).HasMaxLength(2).IsRequired();
            entity.Property(profile => profile.EmergencyWhatsApp).HasMaxLength(32);
            entity.Property(profile => profile.EmergencyEmail).HasMaxLength(254);
            entity.Property(profile => profile.EmergencyMessageTemplate).HasMaxLength(1000);
            entity.HasIndex(profile => profile.UserId).IsUnique();
            entity.HasMany(profile => profile.Preferences)
                .WithOne()
                .HasForeignKey(preference => preference.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(254).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(user => user.Role).HasMaxLength(32).IsRequired().HasDefaultValue(AdminRoles.Traveler);
            entity.HasIndex(user => user.Email).IsUnique();
        });

        modelBuilder.Entity<AuthToken>(entity =>
        {
            entity.ToTable("auth_tokens");
            entity.HasKey(token => token.Id);
            entity.Property(token => token.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(token => token.TokenHash).IsUnique();
            entity.HasIndex(token => new { token.UserId, token.ExpiresAtUtc });
        });

        modelBuilder.Entity<VerificationCode>(entity =>
        {
            entity.ToTable("verification_codes");
            entity.HasKey(code => code.Id);
            entity.Property(code => code.CodeHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(code => new { code.UserId, code.Purpose, code.ExpiresAtUtc });
        });

        modelBuilder.Entity<ProfilePreference>(entity =>
        {
            entity.ToTable("profile_preferences");
            entity.HasKey(preference => preference.Id);
            entity.Property(preference => preference.Category).HasMaxLength(50).IsRequired();
            entity.Property(preference => preference.Value).HasMaxLength(120).IsRequired();
            entity.HasIndex(preference => new { preference.ProfileId, preference.Category, preference.Value }).IsUnique();
        });

        modelBuilder.Entity<LocalizationLanguage>(entity =>
        {
            entity.ToTable("localization_languages"); entity.HasKey(item => item.Id);
            entity.Property(item => item.Code).HasMaxLength(10).IsRequired();
            entity.Property(item => item.Name).HasMaxLength(80).IsRequired();
            entity.Property(item => item.NativeName).HasMaxLength(80).IsRequired();
            entity.HasIndex(item => item.Code).IsUnique();
        });

        modelBuilder.Entity<LocalizationResource>(entity =>
        {
            entity.ToTable("localization_resources"); entity.HasKey(item => item.Id);
            entity.Property(item => item.LanguageCode).HasMaxLength(10).IsRequired();
            entity.Property(item => item.Namespace).HasMaxLength(80).IsRequired();
            entity.Property(item => item.ResourceKey).HasMaxLength(160).IsRequired();
            entity.Property(item => item.TranslationValue).HasMaxLength(4000).IsRequired();
            entity.HasIndex(item => new { item.LanguageCode, item.Namespace, item.ResourceKey }).IsUnique();
        });

        modelBuilder.Entity<LocalizationVersion>(entity =>
        {
            entity.ToTable("localization_versions"); entity.HasKey(item => item.Id);
            entity.Property(item => item.LanguageCode).HasMaxLength(10).IsRequired();
            entity.Property(item => item.BundleJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(item => new { item.LanguageCode, item.Version }).IsUnique();
            entity.HasIndex(item => new { item.LanguageCode, item.IsPublished, item.Version });
        });

        modelBuilder.Entity<TravelAdvisory>(entity =>
        {
            entity.ToTable("travel_advisories"); entity.HasKey(item => item.CountryCode);
            entity.Property(item => item.CountryCode).HasMaxLength(2);
            entity.Property(item => item.SourceSlug).HasMaxLength(80).IsRequired();
            entity.Property(item => item.AlertStatuses).HasColumnType("jsonb").IsRequired();
            entity.Property(item => item.Sections).HasColumnType("jsonb").IsRequired();
        });
        modelBuilder.Entity<Country>(entity =>
        {
            entity.ToTable("countries"); entity.HasKey(item => item.Code);
            entity.Property(item => item.Code).HasMaxLength(2);
            entity.Property(item => item.EnglishName).HasMaxLength(120).IsRequired();
            entity.Property(item => item.ArabicName).HasMaxLength(120).IsRequired();
            entity.Property(item => item.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(item => item.PriceLevel).HasPrecision(9, 4);
        });
        modelBuilder.Entity<Place>(entity =>
        {
            entity.ToTable("places"); entity.HasKey(item => item.Id);
            entity.Property(item => item.ExternalId).HasMaxLength(40).IsRequired();
            entity.Property(item => item.Source).HasMaxLength(40).IsRequired();
            entity.Property(item => item.EnglishName).HasMaxLength(300).IsRequired();
            entity.Property(item => item.ArabicName).HasMaxLength(300);
            entity.Property(item => item.Latitude).HasPrecision(9, 6);
            entity.Property(item => item.Longitude).HasPrecision(9, 6);
            entity.Property(item => item.Category).HasConversion<string>().HasMaxLength(30);
            entity.Property(item => item.OsmKey).HasMaxLength(40);
            entity.HasIndex(item => new { item.Source, item.ExternalId }).IsUnique();
            entity.HasIndex(item => new { item.Latitude, item.Longitude });
        });
        modelBuilder.Entity<MapAmenity>(entity =>
        {
            entity.ToTable("map_amenities"); entity.HasKey(item => item.Id);
            entity.Property(item => item.OsmKey).HasMaxLength(40).IsRequired();
            entity.Property(item => item.Kind).HasConversion<string>().HasMaxLength(20);
            entity.Property(item => item.Subtype).HasMaxLength(40).IsRequired();
            entity.Property(item => item.Name).HasMaxLength(300);
            entity.Property(item => item.ArabicName).HasMaxLength(300);
            entity.Property(item => item.EnglishName).HasMaxLength(300);
            entity.Property(item => item.Cuisine).HasMaxLength(200);
            entity.Property(item => item.OpeningHours).HasMaxLength(500);
            entity.Property(item => item.Phone).HasMaxLength(100);
            entity.Property(item => item.Website).HasMaxLength(500);
            entity.Property(item => item.Latitude).HasPrecision(9, 6);
            entity.Property(item => item.Longitude).HasPrecision(9, 6);
            entity.HasIndex(item => item.OsmKey).IsUnique();
            entity.HasIndex(item => new { item.Kind, item.Latitude, item.Longitude });
        });
        modelBuilder.Entity<MapAmenityTile>(entity =>
        {
            entity.ToTable("map_amenity_tiles"); entity.HasKey(item => item.Id);
            entity.Property(item => item.Key).HasMaxLength(40).IsRequired();
            entity.HasIndex(item => item.Key).IsUnique();
        });
        modelBuilder.Entity<PlaceArea>(entity =>
        {
            entity.ToTable("place_areas"); entity.HasKey(item => item.Id);
            entity.Property(item => item.RadiusKm).HasPrecision(6, 2);
            entity.HasIndex(item => item.CityId).IsUnique();
            entity.HasOne<City>().WithMany().HasForeignKey(item => item.CityId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<City>(entity =>
        {
            entity.ToTable("cities"); entity.HasKey(item => item.Id);
            entity.Property(item => item.CountryCode).HasMaxLength(2).IsRequired();
            entity.Property(item => item.EnglishName).HasMaxLength(160).IsRequired();
            entity.Property(item => item.ArabicName).HasMaxLength(160).IsRequired();
            entity.Property(item => item.Latitude).HasPrecision(9, 6);
            entity.Property(item => item.Longitude).HasPrecision(9, 6);
            entity.Property(item => item.ArabicNameSource).HasMaxLength(20).IsRequired().HasDefaultValue(CityNameSources.None);
            entity.HasIndex(item => item.GeoNameId).IsUnique();
            entity.HasIndex(item => new { item.CountryCode, item.Population });
            entity.HasIndex(item => new { item.CountryCode, item.EnglishName }).IsUnique();
        });
        modelBuilder.Entity<Currency>(entity =>
        {
            entity.ToTable("currencies"); entity.HasKey(item => item.Code);
            entity.Property(item => item.Code).HasMaxLength(3);
            entity.Property(item => item.EnglishName).HasMaxLength(100).IsRequired();
            entity.Property(item => item.ArabicName).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Symbol).HasMaxLength(12).IsRequired();
        });
        modelBuilder.Entity<ExchangeRate>(entity =>
        {
            entity.ToTable("exchange_rates"); entity.HasKey(item => item.QuoteCurrency);
            entity.Property(item => item.BaseCurrency).HasMaxLength(3).IsRequired();
            entity.Property(item => item.QuoteCurrency).HasMaxLength(3);
            entity.Property(item => item.Source).HasMaxLength(80).IsRequired();
            entity.Property(item => item.UnitsPerUsd).HasPrecision(18, 6);
        });
        modelBuilder.Entity<CountryTravelGuide>(entity =>
        {
            entity.ToTable("country_travel_guides"); entity.HasKey(item => item.CountryCode);
            entity.Property(item => item.CountryCode).HasMaxLength(2);
            entity.Property(item => item.Languages).HasColumnType("jsonb").IsRequired();
            entity.Property(item => item.PaymentMethods).HasColumnType("jsonb").IsRequired();
            entity.Property(item => item.TransportModes).HasColumnType("jsonb").IsRequired();
            entity.Property(item => item.CultureAr).HasMaxLength(2000).IsRequired();
            entity.Property(item => item.CultureEn).HasMaxLength(2000).IsRequired();
            entity.Property(item => item.Source).HasMaxLength(120).IsRequired();
            entity.Property(item => item.LanguageCodes).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(item => item.CallingCode).HasMaxLength(20);
            entity.Property(item => item.FactsSource).HasMaxLength(120);
        });
        modelBuilder.Entity<VisaRequirement>(entity =>
        {
            entity.ToTable("visa_requirements"); entity.HasKey(item => new { item.NationalityCode, item.DestinationCode });
            entity.Property(item => item.NationalityCode).HasMaxLength(2);
            entity.Property(item => item.DestinationCode).HasMaxLength(2);
            entity.Property(item => item.Status).HasMaxLength(40).IsRequired();
            entity.Property(item => item.NotesAr).HasMaxLength(2000).IsRequired();
            entity.Property(item => item.NotesEn).HasMaxLength(2000).IsRequired();
            entity.Property(item => item.Source).HasMaxLength(120).IsRequired();
            entity.Property(item => item.SourceUrl).HasMaxLength(1000);
            entity.Property(item => item.ConfidenceLevel).HasMaxLength(32).IsRequired();
            entity.Property(item => item.VerificationStatus).HasMaxLength(32).IsRequired();
        });
        modelBuilder.Entity<Trip>(entity =>
        {
            entity.ToTable("trips"); entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(160).IsRequired();
            entity.Property(item => item.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(item => item.StartDate).HasColumnType("date");
            entity.Property(item => item.Budget).HasPrecision(18, 2);
            entity.HasIndex(item => new { item.UserId, item.CreatedAtUtc });
            entity.HasMany(item => item.Destinations).WithOne().HasForeignKey(item => item.TripId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(item => item.ItineraryVersion).HasDefaultValue(0).IsConcurrencyToken();
            entity.HasMany(item => item.Stops).WithOne().HasForeignKey(item => item.TripId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<TripStop>(entity =>
        {
            entity.ToTable("trip_stops"); entity.HasKey(item => item.Id);
            // Ids are created in the domain. Without this, EF treats a new child added to a loaded trip as an existing row and updates nothing.
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Time).HasMaxLength(5);
            entity.Property(item => item.Detail).HasMaxLength(1000);
            entity.Property(item => item.Description).HasMaxLength(2000);
            entity.Property(item => item.DurationText).HasMaxLength(80);
            entity.Property(item => item.Icon).HasMaxLength(16);
            entity.Property(item => item.Cost).HasPrecision(18, 2);
            entity.Property(item => item.Latitude).HasPrecision(9, 6);
            entity.Property(item => item.Longitude).HasPrecision(9, 6);
            entity.Property(item => item.MapQuery).HasMaxLength(300);
            entity.Property(item => item.TravelFromPrevious).HasMaxLength(200);
            entity.Property(item => item.Extras).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
            entity.HasIndex(item => new { item.TripId, item.DayIndex, item.Position }).IsUnique();
        });
        modelBuilder.Entity<TripDestination>(entity =>
        {
            entity.ToTable("trip_destinations"); entity.HasKey(item => item.Id);
            // Ids are created in the domain. Without this, EF treats a new child added to a loaded trip as an existing row and updates nothing.
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.Property(item => item.CountryCode).HasMaxLength(2).IsRequired();
            entity.Property(item => item.CityName).HasMaxLength(160).IsRequired();
            entity.HasIndex(item => new { item.TripId, item.Order }).IsUnique();
        });
        modelBuilder.Entity<ActivityEvent>(entity =>
        {
            entity.ToTable("activity_events"); entity.HasKey(item => item.Id);
            entity.Property(item => item.EventType).HasMaxLength(80).IsRequired();
            entity.Property(item => item.EntityType).HasMaxLength(80);
            entity.Property(item => item.EntityId).HasMaxLength(80);
            entity.Property(item => item.MetadataJson).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
            entity.HasIndex(item => new { item.UserId, item.OccurredAtUtc });
            entity.HasIndex(item => new { item.EventType, item.OccurredAtUtc });
            entity.HasIndex(item => new { item.EntityType, item.EntityId, item.OccurredAtUtc });
        });
        modelBuilder.Entity<WorkerInstance>(entity =>
        {
            entity.ToTable("worker_instances"); entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasMaxLength(180); entity.Property(item => item.Name).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Version).HasMaxLength(64).IsRequired(); entity.Property(item => item.Status).HasMaxLength(32).IsRequired();
            entity.Property(item => item.LastActivity).HasMaxLength(500); entity.HasIndex(item => item.LastHeartbeatAtUtc);
        });
        modelBuilder.Entity<WorkerHeartbeat>(entity =>
        {
            entity.ToTable("worker_heartbeats"); entity.HasKey(item => item.Id); entity.Property(item => item.WorkerInstanceId).HasMaxLength(180).IsRequired();
            entity.Property(item => item.Activity).HasMaxLength(500); entity.HasIndex(item => new { item.WorkerInstanceId, item.OccurredAtUtc });
        });
        modelBuilder.Entity<ReferenceRefreshJob>(entity =>
        {
            entity.ToTable("reference_refresh_jobs"); entity.HasKey(item => item.Id); entity.Property(item => item.WorkerName).HasMaxLength(100).IsRequired();
            entity.Property(item => item.JobType).HasMaxLength(120).IsRequired(); entity.Property(item => item.Provider).HasMaxLength(120).IsRequired();
            entity.Property(item => item.CorrelationId).HasMaxLength(64).IsRequired(); entity.Property(item => item.Status).HasMaxLength(32).IsRequired();
            entity.Property(item => item.ResultSummary).HasMaxLength(2000); entity.Property(item => item.ErrorMessage).HasMaxLength(2000);
            entity.HasIndex(item => new { item.Status, item.CreatedAtUtc }); entity.HasIndex(item => item.CorrelationId).IsUnique();
        });
        modelBuilder.Entity<AdminAuditLog>(entity =>
        {
            entity.ToTable("admin_audit_logs"); entity.HasKey(item => item.Id); entity.Property(item => item.Action).HasMaxLength(120).IsRequired();
            entity.Property(item => item.TargetType).HasMaxLength(120).IsRequired(); entity.Property(item => item.TargetId).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Detail).HasMaxLength(2000); entity.HasIndex(item => item.CreatedAtUtc);
        });
        modelBuilder.Entity<RouteBorderAssessment>(entity =>
        {
            entity.ToTable("route_border_assessments"); entity.HasKey(item => item.Id); entity.Property(item => item.DepartureCountryCode).HasMaxLength(2).IsRequired();
            entity.Property(item => item.DestinationCountryCode).HasMaxLength(2).IsRequired(); entity.Property(item => item.Status).HasMaxLength(32).IsRequired();
            entity.Property(item => item.SourceProvider).HasMaxLength(120); entity.Property(item => item.SourceUrl).HasMaxLength(1000); entity.HasIndex(item => new { item.TripId, item.Sequence });
        });
        modelBuilder.Entity<RouteAlert>(entity =>
        {
            entity.ToTable("route_alerts"); entity.HasKey(item => item.Id); entity.Property(item => item.Severity).HasMaxLength(32).IsRequired();
            entity.Property(item => item.Title).HasMaxLength(300).IsRequired(); entity.Property(item => item.Description).HasMaxLength(2000).IsRequired(); entity.Property(item => item.RequiredAction).HasMaxLength(2000).IsRequired();
            entity.Property(item => item.AffectedCountryCode).HasMaxLength(2); entity.Property(item => item.SourceProvider).HasMaxLength(120); entity.Property(item => item.SourceUrl).HasMaxLength(1000);
            entity.Property(item => item.ConfidenceLevel).HasMaxLength(32).IsRequired(); entity.Property(item => item.VerificationStatus).HasMaxLength(32).IsRequired();
            entity.HasIndex(item => new { item.TripId, item.CreatedAtUtc });
        });
    }
}
