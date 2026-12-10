namespace TravelCompanion.Domain.Identity;

public sealed class AuthToken
{
    private AuthToken() { }

    public AuthToken(Guid userId, string tokenHash, DateTimeOffset expiresAtUtc, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); UserId = userId; TokenHash = tokenHash; ExpiresAtUtc = expiresAtUtc; CreatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public bool IsActive(DateTimeOffset now) => RevokedAtUtc is null && ExpiresAtUtc > now;
    public void Revoke(DateTimeOffset now) => RevokedAtUtc = now;
}
