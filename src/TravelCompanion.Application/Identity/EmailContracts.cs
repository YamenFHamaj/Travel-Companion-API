namespace TravelCompanion.Application.Identity;

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendVerificationCodeAsync(string recipient, string code, TimeSpan validFor, CancellationToken cancellationToken);
    Task SendPasswordResetCodeAsync(string recipient, string code, TimeSpan validFor, CancellationToken cancellationToken);
}

public sealed class EmailDeliveryException(string message) : Exception(message);
