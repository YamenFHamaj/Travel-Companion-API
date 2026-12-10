namespace TravelCompanion.Domain.Identity;

public sealed class User
{
    private User() { }

    public User(Guid id, string email, string passwordHash, DateTimeOffset now)
    {
        Id = id;
        Email = email;
        PasswordHash = passwordHash;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public bool EmailVerified { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void VerifyEmail(DateTimeOffset now) { EmailVerified = true; UpdatedAtUtc = now; }
    public void ChangePassword(string passwordHash, DateTimeOffset now) { PasswordHash = passwordHash; UpdatedAtUtc = now; }
}
