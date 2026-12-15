using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelCompanion.Application.Identity;

namespace TravelCompanion.Infrastructure.Identity;

public sealed class EmailSettings
{
    public const string SectionName = "Email";
    public string ResendApiKey { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string FromName { get; set; } = "Travel Companion";
}

public sealed class ResendEmailSender(
    HttpClient client,
    IOptions<EmailSettings> settings,
    ILogger<ResendEmailSender> logger) : IEmailSender
{
    private static readonly Action<ILogger, int, Exception?> EmailRejected =
        LoggerMessage.Define<int>(LogLevel.Warning, new EventId(1, "ResendEmailRejected"),
            "Resend rejected an email request with status {StatusCode}.");
    private readonly EmailSettings settings = settings.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.ResendApiKey) && !string.IsNullOrWhiteSpace(settings.From);

    public Task SendVerificationCodeAsync(string recipient, string code, TimeSpan validFor, CancellationToken cancellationToken) =>
        SendAsync(recipient, "Verify your Travel Companion email", $"Your verification code is <strong>{WebUtility.HtmlEncode(code)}</strong>.", validFor, cancellationToken);

    public Task SendPasswordResetCodeAsync(string recipient, string code, TimeSpan validFor, CancellationToken cancellationToken) =>
        SendAsync(recipient, "Reset your Travel Companion password", $"Your password reset code is <strong>{WebUtility.HtmlEncode(code)}</strong>.", validFor, cancellationToken);

    private async Task SendAsync(string recipient, string subject, string lead, TimeSpan validFor, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            throw new EmailDeliveryException("Email delivery is not configured.");

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", settings.ResendApiKey);
        request.Content = JsonContent.Create(new
        {
            from = $"{settings.FromName} <{settings.From}>",
            to = new[] { recipient },
            subject,
            html = $"<p>{lead}</p><p>This code expires in {(int)Math.Ceiling(validFor.TotalMinutes)} minutes.</p>"
        });

        using var response = await client.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode) return;

        EmailRejected(logger, (int)response.StatusCode, null);
        throw new EmailDeliveryException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Email delivery credentials were rejected.",
            HttpStatusCode.Forbidden => "The email sender domain is not verified.",
            HttpStatusCode.TooManyRequests => "Email delivery is temporarily rate limited. Please try again shortly.",
            _ => "We could not send the verification email. Please try again shortly."
        });
    }
}
