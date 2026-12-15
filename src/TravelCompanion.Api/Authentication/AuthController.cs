using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.Identity;
using TravelCompanion.Application.Analytics;
using TravelCompanion.Domain.Analytics;

namespace TravelCompanion.Api.Authentication;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(IAuthService authService, IActivityTracker activityTracker) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<AuthResultModel>> Register(RegisterModel model, CancellationToken cancellationToken)
    {
        AuthResultModel? result;
        try { result = await authService.RegisterAsync(model, cancellationToken); }
        catch (EmailDeliveryException exception) { return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: exception.Message); }
        if (result is null) return Conflict(new ProblemDetails { Title = "An account already exists for this email." });
        await activityTracker.TrackAsync(result.User.Id, ActivityEventTypes.UserRegistered, "User", result.User.Id.ToString(), null, cancellationToken);
        return Created("/api/v1/auth/me", result);
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResultModel>> Login(LoginModel model, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(model, cancellationToken);
        if (result is null) return Unauthorized(new ProblemDetails { Title = "Invalid email or password." });
        await activityTracker.TrackAsync(result.User.Id, ActivityEventTypes.UserLoggedIn, "User", result.User.Id.ToString(), null, cancellationToken);
        return Ok(result);
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResultModel>> Refresh(RefreshModel model, CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(model, cancellationToken);
        return result is null ? Unauthorized(new ProblemDetails { Title = "Refresh token is invalid or expired." }) : Ok(result);
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshModel model, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        return await authService.LogoutAsync(userId, model.RefreshToken, cancellationToken) ? NoContent() : Unauthorized();
    }

    [HttpPost("verify-email")]
    public async Task<ActionResult<OperationResultModel>> VerifyEmail(VerifyEmailModel model, CancellationToken cancellationToken)
    {
        var result = await authService.VerifyEmailAsync(model, cancellationToken);
        return result.Succeeded ? Ok(result) : BadRequest(new ProblemDetails { Title = "Verification code is invalid or expired." });
    }

    [HttpPost("resend-verification")]
    public async Task<ActionResult<OperationResultModel>> ResendVerification(ForgotPasswordModel model, CancellationToken cancellationToken)
    {
        try { return Ok(await authService.ResendVerificationAsync(model.Email, cancellationToken)); }
        catch (EmailDeliveryException exception) { return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: exception.Message); }
    }

    [HttpPost("forgot-password")]
    public async Task<ActionResult<OperationResultModel>> ForgotPassword(ForgotPasswordModel model, CancellationToken cancellationToken)
    {
        try { return Ok(await authService.ForgotPasswordAsync(model, cancellationToken)); }
        catch (EmailDeliveryException exception) { return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: exception.Message); }
    }

    [HttpPost("reset-password")]
    public async Task<ActionResult<OperationResultModel>> ResetPassword(ResetPasswordModel model, CancellationToken cancellationToken)
    {
        var result = await authService.ResetPasswordAsync(model, cancellationToken);
        return result.Succeeded ? Ok(result) : BadRequest(new ProblemDetails { Title = "Reset code is invalid or expired." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<AuthUserModel>> Me(CancellationToken cancellationToken)
    {
        var result = await authService.GetCurrentUserAsync(GetUserId(), cancellationToken);
        return result is null ? Unauthorized() : Ok(result);
    }

    private Guid GetUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
}
