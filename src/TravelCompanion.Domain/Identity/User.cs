namespace TravelCompanion.Domain.Identity;

using TravelCompanion.Domain.Administration;

public sealed class User
{
    private User() { }

    public User(Guid id, string email, string passwordHash, DateTimeOffset now)
    {
        Id = id;
        Email = email;
        PasswordHash = passwordHash;
        Role = AdminRoles.Traveler;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public bool EmailVerified { get; private set; }
    public string Role { get; private set; } = AdminRoles.Traveler;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void VerifyEmail(DateTimeOffset now) { EmailVerified = true; UpdatedAtUtc = now; }
    public void ChangePassword(string passwordHash, DateTimeOffset now) { PasswordHash = passwordHash; UpdatedAtUtc = now; }
    public void AssignRole(string role, DateTimeOffset now) { Role = role; UpdatedAtUtc = now; }
}
