namespace TravelCompanion.Domain.Localization;

public sealed class LocalizationLanguage
{
    private LocalizationLanguage() { }

    public LocalizationLanguage(string code, string name, string nativeName, bool isDefault, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); Code = code.ToLowerInvariant(); Name = name; NativeName = nativeName;
        IsEnabled = true; IsDefault = isDefault; CreatedAtUtc = now; UpdatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string NativeName { get; private set; } = string.Empty;
    public bool IsEnabled { get; private set; }
    public bool IsDefault { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
}
