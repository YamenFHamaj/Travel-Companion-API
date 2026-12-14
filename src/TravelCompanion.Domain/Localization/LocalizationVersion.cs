namespace TravelCompanion.Domain.Localization;

/// <summary>Immutable published resource bundle. Draft rows are never served to public clients.</summary>
public sealed class LocalizationVersion
{
    private LocalizationVersion() { }

    public LocalizationVersion(string languageCode, int version, string bundleJson, DateTimeOffset publishedAtUtc)
    {
        Id = Guid.NewGuid(); LanguageCode = languageCode.ToLowerInvariant(); Version = version;
        BundleJson = bundleJson; PublishedAtUtc = publishedAtUtc; IsPublished = true;
    }

    public Guid Id { get; private set; }
    public string LanguageCode { get; private set; } = string.Empty;
    public int Version { get; private set; }
    public string BundleJson { get; private set; } = "{}";
    public DateTimeOffset PublishedAtUtc { get; private set; }
    public bool IsPublished { get; private set; }
}
