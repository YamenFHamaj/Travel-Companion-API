using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TravelCompanion.Application.Identity;
using TravelCompanion.Application.Profiles;
using TravelCompanion.Domain.Identity;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Identity;

public sealed class AuthSettings
{
    public const string SectionName = "Authentication";
    public bool ExposeDevelopmentCodes { get; set; }
    public int RefreshTokenDays { get; set; } = 30;
    public int VerificationCodeMinutes { get; set; } = 10;
}

public sealed class AuthService(
    AppDbContext database,
    IProfileService profileService,
    IAccessTokenIssuer accessTokenIssuer,
    IEmailSender emailSender,
    IOptions<AuthSettings> settings,
    TimeProvider timeProvider) : IAuthService
{
    public async Task<AuthResultModel?> RegisterAsync(RegisterModel model, CancellationToken cancellationToken)
    {
        if (!emailSender.IsConfigured) throw new EmailDeliveryException("Email delivery is not configured.");
        var email = NormalizeEmail(model.Email);
        if (await database.Users.AnyAsync(user => user.Email == email, cancellationToken)) return null;

        var now = timeProvider.GetUtcNow();
        var user = new User(Guid.NewGuid(), email, HashPassword(model.Password), now);
        database.Users.Add(user);
        var profile = await profileService.CreateAsync(model.Profile, cancellationToken);
        var profileEntity = await database.Profiles.SingleAsync(item => item.Id == profile.Id, cancellationToken);
        profileEntity.AssignUser(user.Id);
        var code = await CreateVerificationCodeAsync(user.Id, VerificationPurpose.EmailVerification, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await emailSender.SendVerificationCodeAsync(email, code, TimeSpan.FromMinutes(settings.Value.VerificationCodeMinutes), cancellationToken);
        return await CreateAuthResultAsync(user, profile.Id, code, cancellationToken);
    }

    public async Task<AuthResultModel?> LoginAsync(LoginModel model, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleOrDefaultAsync(item => item.Email == NormalizeEmail(model.Email), cancellationToken);
        if (user is null || !VerifyPassword(model.Password, user.PasswordHash)) return null;
        var profile = await database.Profiles.SingleOrDefaultAsync(item => item.UserId == user.Id, cancellationToken);
        return profile is null ? null : await CreateAuthResultAsync(user, profile.Id, null, cancellationToken);
    }

    public async Task<AuthResultModel?> RefreshAsync(RefreshModel model, CancellationToken cancellationToken)
    {
        var token = await database.AuthTokens.SingleOrDefaultAsync(item => item.TokenHash == Hash(model.RefreshToken), cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (token is null || !token.IsActive(now)) return null;
        var user = await database.Users.SingleAsync(item => item.Id == token.UserId, cancellationToken);
        var profile = await database.Profiles.SingleOrDefaultAsync(item => item.UserId == user.Id, cancellationToken);
        if (profile is null) return null;
        token.Revoke(now);
        await database.SaveChangesAsync(cancellationToken);
        return await CreateAuthResultAsync(user, profile.Id, null, cancellationToken);
    }

    public async Task<bool> LogoutAsync(Guid userId, string refreshToken, CancellationToken cancellationToken)
    {
        var token = await database.AuthTokens.SingleOrDefaultAsync(item => item.UserId == userId && item.TokenHash == Hash(refreshToken), cancellationToken);
        if (token is null || !token.IsActive(timeProvider.GetUtcNow())) return false;
        token.Revoke(timeProvider.GetUtcNow());
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<OperationResultModel> VerifyEmailAsync(VerifyEmailModel model, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleOrDefaultAsync(item => item.Email == NormalizeEmail(model.Email), cancellationToken);
        if (user is null) return new(false);
        var code = await GetUsableCodeAsync(user.Id, VerificationPurpose.EmailVerification, model.Code, cancellationToken);
        if (code is null) return new(false);
        var now = timeProvider.GetUtcNow(); code.MarkUsed(now); user.VerifyEmail(now);
        await database.SaveChangesAsync(cancellationToken); return new(true);
    }

    public async Task<OperationResultModel> ResendVerificationAsync(string email, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleOrDefaultAsync(item => item.Email == NormalizeEmail(email), cancellationToken);
        if (user is null || user.EmailVerified) return new(true);
        var code = await CreateVerificationCodeAsync(user.Id, VerificationPurpose.EmailVerification, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await emailSender.SendVerificationCodeAsync(user.Email, code, TimeSpan.FromMinutes(settings.Value.VerificationCodeMinutes), cancellationToken);
        return new(true, DevelopmentCode(code));
    }

    public async Task<OperationResultModel> ForgotPasswordAsync(ForgotPasswordModel model, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleOrDefaultAsync(item => item.Email == NormalizeEmail(model.Email), cancellationToken);
        if (user is null) return new(true);
        var code = await CreateVerificationCodeAsync(user.Id, VerificationPurpose.PasswordReset, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await emailSender.SendPasswordResetCodeAsync(user.Email, code, TimeSpan.FromMinutes(settings.Value.VerificationCodeMinutes), cancellationToken);
        return new(true, DevelopmentCode(code));
    }

    public async Task<OperationResultModel> ResetPasswordAsync(ResetPasswordModel model, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleOrDefaultAsync(item => item.Email == NormalizeEmail(model.Email), cancellationToken);
        if (user is null) return new(false);
        var code = await GetUsableCodeAsync(user.Id, VerificationPurpose.PasswordReset, model.Code, cancellationToken);
        if (code is null) return new(false);
        var now = timeProvider.GetUtcNow(); code.MarkUsed(now); user.ChangePassword(HashPassword(model.NewPassword), now);
        foreach (var token in await database.AuthTokens.Where(item => item.UserId == user.Id && item.RevokedAtUtc == null).ToListAsync(cancellationToken)) token.Revoke(now);
        await database.SaveChangesAsync(cancellationToken); return new(true);
    }

    public async Task<AuthUserModel?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var row = await (from user in database.Users
                         join profile in database.Profiles on user.Id equals profile.UserId
                         where user.Id == userId
                         select new { user, profile.Id }).SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : new(row.user.Id, row.user.Email, row.user.EmailVerified, row.Id, row.user.Role);
    }

    private async Task<AuthResultModel> CreateAuthResultAsync(User user, Guid profileId, string? verificationCode, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        database.AuthTokens.Add(new AuthToken(user.Id, Hash(refreshToken), now.AddDays(settings.Value.RefreshTokenDays), now));
        await database.SaveChangesAsync(cancellationToken);
        var access = accessTokenIssuer.Issue(user.Id, user.Email, user.EmailVerified, user.Role);
        return new(new(user.Id, user.Email, user.EmailVerified, profileId, user.Role), access.Token, refreshToken, access.ExpiresAtUtc, DevelopmentCode(verificationCode));
    }

    private async Task<string> CreateVerificationCodeAsync(Guid userId, VerificationPurpose purpose, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
        var existing = await database.VerificationCodes.Where(item => item.UserId == userId && item.Purpose == purpose && item.UsedAtUtc == null).ToListAsync(cancellationToken);
        foreach (var item in existing) item.MarkUsed(now);
        database.VerificationCodes.Add(new VerificationCode(userId, purpose, Hash(code), now.AddMinutes(settings.Value.VerificationCodeMinutes), now));
        return code;
    }

    private async Task<VerificationCode?> GetUsableCodeAsync(Guid userId, VerificationPurpose purpose, string code, CancellationToken cancellationToken) =>
        await database.VerificationCodes.OrderByDescending(item => item.CreatedAtUtc)
            .FirstOrDefaultAsync(item => item.UserId == userId && item.Purpose == purpose && item.CodeHash == Hash(code) && item.UsedAtUtc == null && item.ExpiresAtUtc > timeProvider.GetUtcNow(), cancellationToken);

    private string? DevelopmentCode(string? code) => settings.Value.ExposeDevelopmentCodes ? code : null;
    private static string NormalizeEmail(string email) => string.Equals(email.Trim(), "admin", StringComparison.OrdinalIgnoreCase)
        ? "admin@travel-companion.local"
        : email.Trim().ToLowerInvariant();
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210000, HashAlgorithmName.SHA512, 32);
        return $"v1.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        var parts = storedHash.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || parts[0] != "v1") return false;
        try
        {
            var salt = Convert.FromBase64String(parts[1]);
            var expected = Convert.FromBase64String(parts[2]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210000, HashAlgorithmName.SHA512, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}
