namespace TravelCompanion.Application.BorderRisk;

public sealed record BorderAssessmentModel(Guid Id, int Sequence, string DepartureCountryCode, string DestinationCountryCode, string Status, string? SourceProvider, string? SourceUrl, DateTimeOffset UpdatedAtUtc);
public sealed record RouteAlertModel(Guid Id, Guid AssessmentId, string Severity, string Title, string Description, string RequiredAction, DateTimeOffset CreatedAtUtc,
    string? AffectedCountryCode, string? SourceProvider, string? SourceUrl, DateTimeOffset? LastVerifiedAtUtc, string ConfidenceLevel, string VerificationStatus);
public sealed record RouteBorderAssessmentResult(IReadOnlyList<BorderAssessmentModel> Crossings, IReadOnlyList<RouteAlertModel> Alerts, DateTimeOffset GeneratedAtUtc);
public interface IRouteRiskAssessmentService
{
    Task<RouteBorderAssessmentResult?> GetAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
    Task<RouteBorderAssessmentResult?> RefreshAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
}
