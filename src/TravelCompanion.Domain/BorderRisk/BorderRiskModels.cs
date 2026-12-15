namespace TravelCompanion.Domain.BorderRisk;

public static class BorderAssessmentStatuses { public const string Unknown = "Unknown"; public const string Possible = "Possible"; public const string Confirmed = "Confirmed"; }
public static class RouteAlertSeverities { public const string Information = "Information"; public const string ActionRequired = "ActionRequired"; public const string Warning = "Warning"; public const string Critical = "Critical"; public const string Unknown = "Unknown"; }

public sealed class RouteBorderAssessment
{
    private RouteBorderAssessment() { }
    public RouteBorderAssessment(Guid id, Guid tripId, int sequence, string departureCountryCode, string destinationCountryCode, string status, DateTimeOffset now)
    { Id = id; TripId = tripId; Sequence = sequence; DepartureCountryCode = departureCountryCode; DestinationCountryCode = destinationCountryCode; Status = status; CreatedAtUtc = now; UpdatedAtUtc = now; }
    public Guid Id { get; private set; }
    public Guid TripId { get; private set; }
    public int Sequence { get; private set; }
    public string DepartureCountryCode { get; private set; } = string.Empty;
    public string DestinationCountryCode { get; private set; } = string.Empty;
    public string Status { get; private set; } = BorderAssessmentStatuses.Unknown;
    public string? SourceProvider { get; private set; }
    public string? SourceUrl { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void RecordRouteGeometryProvider(string provider, DateTimeOffset updatedAtUtc)
    {
        SourceProvider = provider;
        UpdatedAtUtc = updatedAtUtc;
    }
}

public sealed class RouteAlert
{
    private RouteAlert() { }
    public RouteAlert(Guid id, Guid tripId, Guid assessmentId, string severity, string title, string description, string requiredAction, DateTimeOffset now,
        string? affectedCountryCode = null, string? sourceProvider = null, string? sourceUrl = null, DateTimeOffset? lastVerifiedAtUtc = null,
        string confidenceLevel = "Unknown", string verificationStatus = "Unknown")
    {
        Id = id; TripId = tripId; AssessmentId = assessmentId; Severity = severity; Title = title; Description = description; RequiredAction = requiredAction;
        CreatedAtUtc = now; AffectedCountryCode = affectedCountryCode; SourceProvider = sourceProvider; SourceUrl = sourceUrl;
        LastVerifiedAtUtc = lastVerifiedAtUtc; ConfidenceLevel = confidenceLevel; VerificationStatus = verificationStatus;
    }
    public Guid Id { get; private set; }
    public Guid TripId { get; private set; }
    public Guid AssessmentId { get; private set; }
    public string Severity { get; private set; } = RouteAlertSeverities.Unknown;
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string RequiredAction { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public string? AffectedCountryCode { get; private set; }
    public string? SourceProvider { get; private set; }
    public string? SourceUrl { get; private set; }
    public DateTimeOffset? LastVerifiedAtUtc { get; private set; }
    public string ConfidenceLevel { get; private set; } = "Unknown";
    public string VerificationStatus { get; private set; } = "Unknown";
}
