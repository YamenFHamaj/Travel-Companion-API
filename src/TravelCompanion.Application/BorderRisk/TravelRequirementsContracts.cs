namespace TravelCompanion.Application.BorderRisk;

/// <summary>
/// Provider-neutral travel-entry lookup. A result is informational unless its verification status is Verified.
/// </summary>
public sealed record TravelRequirementLookup(
    string NationalityCode,
    string DestinationCountryCode,
    string Status,
    string Notes,
    string? SourceProvider,
    string? SourceUrl,
    DateTimeOffset? LastVerifiedAtUtc,
    string ConfidenceLevel,
    string VerificationStatus);

public interface ITravelRequirementsProvider
{
    Task<TravelRequirementLookup> GetEntryRequirementAsync(string nationalityCode, string destinationCountryCode, DateOnly travelDate, CancellationToken cancellationToken);
}
