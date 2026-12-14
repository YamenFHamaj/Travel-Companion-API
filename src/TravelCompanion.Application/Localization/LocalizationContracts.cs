namespace TravelCompanion.Application.Localization;

public sealed record LocalizationLanguageModel(string Code, string Name, string NativeName, bool IsDefault);
public sealed record LocalizationVersionModel(string LanguageCode, int Version, DateTimeOffset PublishedAt);
public sealed record LocalizationBundleModel(string LanguageCode, int Version, string Direction, string BundleJson, DateTimeOffset PublishedAt);

public interface ILocalizationService
{
    Task<IReadOnlyCollection<LocalizationLanguageModel>> GetLanguagesAsync(CancellationToken cancellationToken);
    Task<LocalizationVersionModel?> GetPublishedVersionAsync(string languageCode, CancellationToken cancellationToken);
    Task<LocalizationBundleModel?> GetPublishedBundleAsync(string languageCode, CancellationToken cancellationToken);
}
