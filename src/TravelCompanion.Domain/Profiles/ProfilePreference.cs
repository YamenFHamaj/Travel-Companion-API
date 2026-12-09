namespace TravelCompanion.Domain.Profiles;

public sealed class ProfilePreference
{
    private ProfilePreference() { }

    public ProfilePreference(Guid profileId, string category, string value)
    {
        ProfileId = profileId;
        Category = category;
        Value = value;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ProfileId { get; private set; }
    public string Category { get; private set; } = string.Empty;
    public string Value { get; private set; } = string.Empty;
}
