namespace TravelCompanion.Application.Profiles;

public sealed record ProfileWriteModel(
    string FirstName,
    string LastName,
    string CountryOfResidenceCode,
    string NationalityCode,
    string PreferredLanguage,
    string PreferredCurrency,
    string TimeFormat,
    bool MarketingConsent,
    string? EmergencyWhatsApp,
    string? EmergencyEmail,
    string? EmergencyMessageTemplate,
    IReadOnlyCollection<string>? TravelInterests,
    IReadOnlyCollection<string>? WeatherPreferences,
    IReadOnlyCollection<string>? DietaryPreferences,
    IReadOnlyCollection<string>? TransportPreferences,
    IReadOnlyCollection<string>? TripTypes,
    IReadOnlyCollection<string>? PreferredDestinations);

public sealed record ProfileReadModel(
    Guid Id,
    string FirstName,
    string LastName,
    string CountryOfResidenceCode,
    string NationalityCode,
    string PreferredLanguage,
    string PreferredCurrency,
    string TimeFormat,
    bool MarketingConsent,
    string? EmergencyWhatsApp,
    string? EmergencyEmail,
    string? EmergencyMessageTemplate,
    IReadOnlyCollection<string> TravelInterests,
    IReadOnlyCollection<string> WeatherPreferences,
    IReadOnlyCollection<string> DietaryPreferences,
    IReadOnlyCollection<string> TransportPreferences,
    IReadOnlyCollection<string> TripTypes,
    IReadOnlyCollection<string> PreferredDestinations,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record ProfileOptionsModel(
    IReadOnlyCollection<string> TravelInterests,
    IReadOnlyCollection<string> WeatherPreferences,
    IReadOnlyCollection<string> DietaryPreferences,
    IReadOnlyCollection<string> TransportPreferences,
    IReadOnlyCollection<string> TripTypes,
    IReadOnlyCollection<string> TimeFormats);

public interface IProfileService
{
    Task<ProfileReadModel> CreateAsync(ProfileWriteModel model, CancellationToken cancellationToken);

    /// <summary>Creates the signed-in user's profile, or returns null when they already have one (one profile per account).</summary>
    Task<ProfileReadModel?> CreateForUserAsync(Guid userId, ProfileWriteModel model, CancellationToken cancellationToken);
    Task<ProfileReadModel?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<ProfileReadModel?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<ProfileReadModel?> UpdateAsync(Guid id, ProfileWriteModel model, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
    ProfileOptionsModel GetOptions();
}
