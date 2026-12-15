using Microsoft.EntityFrameworkCore;
using TravelCompanion.Application.Profiles;
using TravelCompanion.Domain.Profiles;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Profiles;

public sealed class ProfileService(AppDbContext database, TimeProvider timeProvider) : IProfileService
{
    public async Task<ProfileReadModel> CreateAsync(ProfileWriteModel model, CancellationToken cancellationToken)
    {
        var profile = CreateProfile(model);
        database.Profiles.Add(profile);
        await database.SaveChangesAsync(cancellationToken);
        return ToReadModel(profile);
    }

    public async Task<ProfileReadModel?> CreateForUserAsync(Guid userId, ProfileWriteModel model, CancellationToken cancellationToken)
    {
        if (await database.Profiles.AnyAsync(item => item.UserId == userId, cancellationToken)) return null;
        var profile = CreateProfile(model);
        profile.AssignUser(userId);
        database.Profiles.Add(profile);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two requests raced; the unique index on UserId kept the first profile.
            database.ChangeTracker.Clear();
            return null;
        }
        return ToReadModel(profile);
    }

    public async Task<ProfileReadModel?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var profile = await ProfileQuery().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return profile is null ? null : ToReadModel(profile);
    }

    public async Task<ProfileReadModel?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var profile = await ProfileQuery().SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        return profile is null ? null : ToReadModel(profile);
    }

    public async Task<ProfileReadModel?> UpdateAsync(Guid id, ProfileWriteModel model, CancellationToken cancellationToken)
    {
        var profile = await ProfileQuery().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (profile is null) return null;

        profile.Update(model.FirstName.Trim(), model.LastName.Trim(), model.CountryOfResidenceCode.ToUpperInvariant(),
            model.NationalityCode.ToUpperInvariant(), model.PreferredLanguage.Trim().ToLowerInvariant(),
            model.PreferredCurrency.ToUpperInvariant(), model.TimeFormat, model.MarketingConsent,
            NormalizeOptional(model.EmergencyWhatsApp), NormalizeOptional(model.EmergencyEmail),
            NormalizeOptional(model.EmergencyMessageTemplate), timeProvider.GetUtcNow());
        await database.SaveChangesAsync(cancellationToken);
        await database.ProfilePreferences
            .Where(preference => preference.ProfileId == id)
            .ExecuteDeleteAsync(cancellationToken);
        database.ProfilePreferences.AddRange(BuildPreferences(id, model));
        await database.SaveChangesAsync(cancellationToken);
        var refreshed = await ProfileQuery().SingleAsync(item => item.Id == id, cancellationToken);
        return ToReadModel(refreshed);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var profile = await database.Profiles.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (profile is null) return false;
        database.Profiles.Remove(profile);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    public ProfileOptionsModel GetOptions() => new(
        ["food", "nature", "culture", "adventure", "family", "relaxation", "city", "shopping", "nightlife", "religious"],
        ["sunny", "mild", "cold", "rainy", "snowy"],
        ["halal", "healthy", "vegetarian", "vegan", "glutenFree"],
        ["publicTransit", "taxi", "privateDriver", "rentalCar", "walking"],
        ["religious", "nature", "adventure", "nightlife", "cultural", "relaxation", "shopping", "family"],
        ["12", "24"]);

    private IQueryable<Profile> ProfileQuery() => database.Profiles.Include(profile => profile.Preferences);

    private Profile CreateProfile(ProfileWriteModel model)
    {
        var profile = new Profile(Guid.NewGuid(), model.FirstName.Trim(), model.LastName.Trim(),
            model.CountryOfResidenceCode.ToUpperInvariant(), model.NationalityCode.ToUpperInvariant(),
            model.PreferredLanguage.Trim().ToLowerInvariant(), model.PreferredCurrency.ToUpperInvariant(), model.TimeFormat,
            model.MarketingConsent, NormalizeOptional(model.EmergencyWhatsApp), NormalizeOptional(model.EmergencyEmail),
            NormalizeOptional(model.EmergencyMessageTemplate), timeProvider.GetUtcNow());
        AddPreferences(profile, model);
        return profile;
    }

    private static void AddPreferences(Profile profile, ProfileWriteModel model)
    {
        foreach (var preference in BuildPreferences(profile.Id, model))
            profile.Preferences.Add(preference);
    }

    private static List<ProfilePreference> BuildPreferences(Guid profileId, ProfileWriteModel model)
    {
        var preferences = new List<ProfilePreference>();
        Add(preferences, profileId, "travelInterest", model.TravelInterests);
        Add(preferences, profileId, "weather", model.WeatherPreferences);
        Add(preferences, profileId, "dietary", model.DietaryPreferences);
        Add(preferences, profileId, "transport", model.TransportPreferences);
        Add(preferences, profileId, "tripType", model.TripTypes);
        Add(preferences, profileId, "preferredDestination", model.PreferredDestinations);
        return preferences;
    }

    private static void Add(List<ProfilePreference> preferences, Guid profileId, string category, IReadOnlyCollection<string>? values)
    {
        foreach (var value in (values ?? []).Select(value => value.Trim()).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            preferences.Add(new ProfilePreference(profileId, category, value));
    }

    private static ProfileReadModel ToReadModel(Profile profile) => new(
        profile.Id, profile.FirstName, profile.LastName, profile.CountryOfResidenceCode, profile.NationalityCode,
        profile.PreferredLanguage, profile.PreferredCurrency, profile.TimeFormat, profile.MarketingConsent,
        profile.EmergencyWhatsApp, profile.EmergencyEmail, profile.EmergencyMessageTemplate,
        Values(profile, "travelInterest"), Values(profile, "weather"), Values(profile, "dietary"),
        Values(profile, "transport"), Values(profile, "tripType"), Values(profile, "preferredDestination"),
        profile.CreatedAtUtc, profile.UpdatedAtUtc);

    private static string[] Values(Profile profile, string category) => profile.Preferences
        .Where(preference => preference.Category == category)
        .Select(preference => preference.Value)
        .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
