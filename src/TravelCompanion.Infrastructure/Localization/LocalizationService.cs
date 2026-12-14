using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TravelCompanion.Application.Localization;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Localization;

public sealed class LocalizationService(AppDbContext database, IMemoryCache cache) : ILocalizationService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public async Task<IReadOnlyCollection<LocalizationLanguageModel>> GetLanguagesAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync("localization:languages", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await database.LocalizationLanguages.AsNoTracking().Where(item => item.IsEnabled)
                .OrderByDescending(item => item.IsDefault).ThenBy(item => item.Code)
                .Select(item => new LocalizationLanguageModel(item.Code, item.Name, item.NativeName, item.IsDefault))
                .ToArrayAsync(cancellationToken);
        }) ?? [];

    public async Task<LocalizationVersionModel?> GetPublishedVersionAsync(string languageCode, CancellationToken cancellationToken)
    {
        var bundle = await GetPublishedBundleAsync(languageCode, cancellationToken);
        return bundle is null ? null : new(bundle.LanguageCode, bundle.Version, bundle.PublishedAt);
    }

    public async Task<LocalizationBundleModel?> GetPublishedBundleAsync(string languageCode, CancellationToken cancellationToken)
    {
        var code = languageCode.ToLowerInvariant();
        return await cache.GetOrCreateAsync($"localization:bundle:{code}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            var version = await database.LocalizationVersions.AsNoTracking().Where(item => item.LanguageCode == code && item.IsPublished)
                .OrderByDescending(item => item.Version).FirstOrDefaultAsync(cancellationToken);
            return version is null ? null : new LocalizationBundleModel(code, version.Version, code == "ar" ? "rtl" : "ltr", version.BundleJson, version.PublishedAtUtc);
        });
    }
}
