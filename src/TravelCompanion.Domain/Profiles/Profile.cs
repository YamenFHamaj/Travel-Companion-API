namespace TravelCompanion.Domain.Profiles;

public sealed class Profile
{
    private Profile() { }

    public Profile(Guid id, string firstName, string lastName, string countryOfResidenceCode, string nationalityCode,
        string preferredLanguage, string preferredCurrency, string timeFormat, bool marketingConsent,
        string? emergencyWhatsApp, string? emergencyEmail, string? emergencyMessageTemplate, DateTimeOffset now)
    {
        Id = id;
        FirstName = firstName;
        LastName = lastName;
        CountryOfResidenceCode = countryOfResidenceCode;
        NationalityCode = nationalityCode;
        PreferredLanguage = preferredLanguage;
        PreferredCurrency = preferredCurrency;
        TimeFormat = timeFormat;
        MarketingConsent = marketingConsent;
        EmergencyWhatsApp = emergencyWhatsApp;
        EmergencyEmail = emergencyEmail;
        EmergencyMessageTemplate = emergencyMessageTemplate;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string CountryOfResidenceCode { get; private set; } = string.Empty;
    public string NationalityCode { get; private set; } = string.Empty;
    public string PreferredLanguage { get; private set; } = string.Empty;
    public string PreferredCurrency { get; private set; } = string.Empty;
    public string TimeFormat { get; private set; } = "24";
    public bool MarketingConsent { get; private set; }
    public string? EmergencyWhatsApp { get; private set; }
    public string? EmergencyEmail { get; private set; }
    public string? EmergencyMessageTemplate { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public ICollection<ProfilePreference> Preferences { get; } = new List<ProfilePreference>();

    public void AssignUser(Guid userId) => UserId = userId;

    public void Update(string firstName, string lastName, string countryOfResidenceCode, string nationalityCode,
        string preferredLanguage, string preferredCurrency, string timeFormat, bool marketingConsent,
        string? emergencyWhatsApp, string? emergencyEmail, string? emergencyMessageTemplate, DateTimeOffset now)
    {
        FirstName = firstName;
        LastName = lastName;
        CountryOfResidenceCode = countryOfResidenceCode;
        NationalityCode = nationalityCode;
        PreferredLanguage = preferredLanguage;
        PreferredCurrency = preferredCurrency;
        TimeFormat = timeFormat;
        MarketingConsent = marketingConsent;
        EmergencyWhatsApp = emergencyWhatsApp;
        EmergencyEmail = emergencyEmail;
        EmergencyMessageTemplate = emergencyMessageTemplate;
        UpdatedAtUtc = now;
    }
}
