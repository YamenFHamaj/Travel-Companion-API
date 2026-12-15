using Microsoft.EntityFrameworkCore;
using TravelCompanion.Application.BorderRisk;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.BorderRisk;

/// <summary>
/// Reads only persisted requirement snapshots. A future licensed or official-source adapter can replace it
/// without changing assessment code. It deliberately treats unknown or unverified data as non-decisive.
/// </summary>
public sealed class StoredTravelRequirementsProvider(AppDbContext database) : ITravelRequirementsProvider
{
    public async Task<TravelRequirementLookup> GetEntryRequirementAsync(string nationalityCode, string destinationCountryCode, DateOnly travelDate, CancellationToken cancellationToken)
    {
        var nationality = nationalityCode.Trim().ToUpperInvariant();
        var destination = destinationCountryCode.Trim().ToUpperInvariant();
        var requirement = await database.VisaRequirements.AsNoTracking().SingleOrDefaultAsync(item =>
            item.NationalityCode == nationality && item.DestinationCode == destination, cancellationToken);

        if (requirement is null)
            return new TravelRequirementLookup(nationality, destination, "unknown", "No verified entry-requirement snapshot is available.", null, null, null, "Unknown", "Unknown");

        return new TravelRequirementLookup(nationality, destination, requirement.Status, requirement.NotesEn,
            requirement.Source, requirement.SourceUrl, requirement.LastVerifiedAtUtc, requirement.ConfidenceLevel, requirement.VerificationStatus);
    }
}
