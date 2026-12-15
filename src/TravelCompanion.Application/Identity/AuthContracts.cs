using TravelCompanion.Application.Profiles;

namespace TravelCompanion.Application.Identity;

public sealed record RegisterModel(string Email, string Password, ProfileWriteModel Profile);
public sealed record LoginModel(string Email, string Password);
public sealed record RefreshModel(string RefreshToken);
public sealed record VerifyEmailModel(string Email, string Code);
public sealed record ForgotPasswordModel(string Email);
public sealed record ResetPasswordModel(string Email, string Code, string NewPassword);
public sealed record AuthUserModel(Guid Id, string Email, bool EmailVerified, Guid ProfileId, string Role);
public sealed record AuthResultModel(AuthUserModel User, string AccessToken, string RefreshToken, DateTimeOffset AccessTokenExpiresAtUtc, string? DevelopmentCode);
public sealed record OperationResultModel(bool Succeeded, string? DevelopmentCode = null);

public sealed record IssuedAccessToken(string Token, DateTimeOffset ExpiresAtUtc);

public interface IAccessTokenIssuer { IssuedAccessToken Issue(Guid userId, string email, bool emailVerified, string role); }

public interface IAuthService
{
    Task<AuthResultModel?> RegisterAsync(RegisterModel model, CancellationToken cancellationToken);
    Task<AuthResultModel?> LoginAsync(LoginModel model, CancellationToken cancellationToken);
    Task<AuthResultModel?> RefreshAsync(RefreshModel model, CancellationToken cancellationToken);
    Task<bool> LogoutAsync(Guid userId, string refreshToken, CancellationToken cancellationToken);
    Task<OperationResultModel> VerifyEmailAsync(VerifyEmailModel model, CancellationToken cancellationToken);
    Task<OperationResultModel> ResendVerificationAsync(string email, CancellationToken cancellationToken);
    Task<OperationResultModel> ForgotPasswordAsync(ForgotPasswordModel model, CancellationToken cancellationToken);
    Task<OperationResultModel> ResetPasswordAsync(ResetPasswordModel model, CancellationToken cancellationToken);
    Task<AuthUserModel?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);
}
