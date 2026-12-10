namespace TravelCompanion.Domain.Identity;

public enum VerificationPurpose { EmailVerification, PasswordReset }

public sealed class VerificationCode
{
    private VerificationCode() { }

    public VerificationCode(Guid userId, VerificationPurpose purpose, string codeHash, DateTimeOffset expiresAtUtc, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); UserId = userId; Purpose = purpose; CodeHash = codeHash; ExpiresAtUtc = expiresAtUtc; CreatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public VerificationPurpose Purpose { get; private set; }
    public string CodeHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UsedAtUtc { get; private set; }
    public bool IsUsable(DateTimeOffset now) => UsedAtUtc is null && ExpiresAtUtc > now;
    public void MarkUsed(DateTimeOffset now) => UsedAtUtc = now;
}
