namespace TravelCompanion.Domain.Localization;

/// <summary>Latest editable draft for one namespaced localization key.</summary>
public sealed class LocalizationResource
{
    private LocalizationResource() { }

    public LocalizationResource(string languageCode, string @namespace, string resourceKey, string translationValue, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); LanguageCode = languageCode.ToLowerInvariant(); Namespace = @namespace;
        ResourceKey = resourceKey; TranslationValue = translationValue; UpdatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public string LanguageCode { get; private set; } = string.Empty;
    public string Namespace { get; private set; } = string.Empty;
    public string ResourceKey { get; private set; } = string.Empty;
    public string TranslationValue { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; private set; }
}
