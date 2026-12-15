using Microsoft.EntityFrameworkCore;
using TravelCompanion.Application.BorderRisk;
using TravelCompanion.Domain.BorderRisk;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.BorderRisk;

/// <summary>Creates only explicit, safe assessments from ordered trip destinations. Exact checkpoints require a configured route provider.</summary>
public sealed class RouteRiskAssessmentService(AppDbContext database, TimeProvider timeProvider, IRouteProvider routeProvider, ITravelRequirementsProvider travelRequirementsProvider) : IRouteRiskAssessmentService
{
    public async Task<RouteBorderAssessmentResult?> GetAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
    {
        var ownsTrip = await database.Trips.AsNoTracking().AnyAsync(trip => trip.Id == tripId && trip.UserId == userId, cancellationToken);
        if (!ownsTrip) return null;
        var crossings = await database.RouteBorderAssessments.AsNoTracking().Where(item => item.TripId == tripId).OrderBy(item => item.Sequence).ToListAsync(cancellationToken);
        var alerts = await database.RouteAlerts.AsNoTracking().Where(item => item.TripId == tripId).OrderBy(item => item.CreatedAtUtc).ToListAsync(cancellationToken);
        return ToResult(crossings, alerts, timeProvider.GetUtcNow());
    }

    public async Task<RouteBorderAssessmentResult?> RefreshAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await database.Trips.Include(item => item.Destinations).SingleOrDefaultAsync(item => item.Id == tripId && item.UserId == userId, cancellationToken);
        if (trip is null) return null;
        var existingAlerts = await database.RouteAlerts.Where(item => item.TripId == tripId).ToListAsync(cancellationToken);
        var existingAssessments = await database.RouteBorderAssessments.Where(item => item.TripId == tripId).ToListAsync(cancellationToken);
        database.RouteAlerts.RemoveRange(existingAlerts); database.RouteBorderAssessments.RemoveRange(existingAssessments);
        var now = timeProvider.GetUtcNow(); var assessments = new List<RouteBorderAssessment>(); var alerts = new List<RouteAlert>();
        var destinations = trip.Destinations.OrderBy(item => item.Order).ToList();
        var nationality = await database.Profiles.AsNoTracking().Where(profile => profile.UserId == userId).Select(profile => profile.NationalityCode).SingleOrDefaultAsync(cancellationToken);
        var countryCodes = destinations.Select(item => item.CountryCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var cities = await database.Cities.AsNoTracking().Where(city => countryCodes.Contains(city.CountryCode)).ToListAsync(cancellationToken);
        for (var index = 1; index < destinations.Count; index++)
        {
            var previous = destinations[index - 1]; var next = destinations[index];
            if (string.Equals(previous.CountryCode, next.CountryCode, StringComparison.OrdinalIgnoreCase)) continue;
            var assessment = new RouteBorderAssessment(Guid.NewGuid(), tripId, assessments.Count + 1, previous.CountryCode, next.CountryCode, BorderAssessmentStatuses.Unknown, now);
            assessments.Add(assessment);
            var origin = FindCity(cities, previous.CountryCode, previous.CityName);
            var destination = FindCity(cities, next.CountryCode, next.CityName);
            var route = origin?.Latitude is not null && origin.Longitude is not null && destination?.Latitude is not null && destination.Longitude is not null
                ? await routeProvider.GetRouteAsync(new RouteRequest(new RoutePoint(origin.Latitude.Value, origin.Longitude.Value), new RoutePoint(destination.Latitude.Value, destination.Longitude.Value), "DRIVE"), cancellationToken)
                : new RouteProviderResult(false, "Route geometry", null, "Coordinates are not available for one or both selected cities.");

            if (route.IsAvailable) assessment.RecordRouteGeometryProvider(route.ProviderName, now);
            alerts.Add(new RouteAlert(Guid.NewGuid(), tripId, assessment.Id, RouteAlertSeverities.Unknown,
                "Border crossing needs verification", route.IsAvailable
                    ? "Route geometry was retrieved, but no authoritative border or entry-requirements provider is configured to confirm a checkpoint or eligibility."
                    : "This itinerary crosses an international border, but route geometry or an authoritative border-information provider is unavailable to confirm a checkpoint or entry requirements.",
                "Confirm the route, border checkpoint, entry and transit rules with official authorities or a licensed travel-requirements provider.", now,
                next.CountryCode, route.IsAvailable ? route.ProviderName : null));
            await AddEntryRequirementAlertAsync(alerts, tripId, assessment.Id, next.CountryCode, nationality, trip.StartDate, now, cancellationToken);
        }
        database.RouteBorderAssessments.AddRange(assessments); database.RouteAlerts.AddRange(alerts); await database.SaveChangesAsync(cancellationToken);
        return ToResult(assessments, alerts, now);
    }

    private static City? FindCity(IEnumerable<City> cities, string countryCode, string cityName) => cities.FirstOrDefault(city =>
        string.Equals(city.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase) &&
        (string.Equals(city.EnglishName, cityName, StringComparison.OrdinalIgnoreCase) || string.Equals(city.ArabicName, cityName, StringComparison.OrdinalIgnoreCase)));

    private async Task AddEntryRequirementAlertAsync(List<RouteAlert> alerts, Guid tripId, Guid assessmentId, string destinationCountryCode, string? nationality, DateOnly travelDate, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(nationality))
        {
            alerts.Add(new RouteAlert(Guid.NewGuid(), tripId, assessmentId, RouteAlertSeverities.ActionRequired,
                "Nationality is required", "Add the traveler's nationality before entry requirements can be checked.",
                "Update your profile nationality, then refresh this assessment.", now, destinationCountryCode));
            return;
        }

        var requirement = await travelRequirementsProvider.GetEntryRequirementAsync(nationality, destinationCountryCode, travelDate, cancellationToken);
        var verified = string.Equals(requirement.VerificationStatus, "Verified", StringComparison.OrdinalIgnoreCase);
        var severity = verified && !string.Equals(requirement.Status, "unknown", StringComparison.OrdinalIgnoreCase)
            ? (requirement.Status.Contains("visa", StringComparison.OrdinalIgnoreCase) ? RouteAlertSeverities.ActionRequired : RouteAlertSeverities.Information)
            : RouteAlertSeverities.Unknown;
        var description = verified && !string.Equals(requirement.Status, "unknown", StringComparison.OrdinalIgnoreCase)
            ? requirement.Notes
            : "No verified entry requirement is available for this nationality and destination. Check an official authority or licensed provider.";
        alerts.Add(new RouteAlert(Guid.NewGuid(), tripId, assessmentId, severity, "Entry requirements", description,
            "Verify entry and transit requirements before travel.", now, destinationCountryCode, requirement.SourceProvider, requirement.SourceUrl,
            requirement.LastVerifiedAtUtc, requirement.ConfidenceLevel, requirement.VerificationStatus));
    }

    private static RouteBorderAssessmentResult ToResult(IEnumerable<RouteBorderAssessment> crossings, IEnumerable<RouteAlert> alerts, DateTimeOffset generatedAtUtc) => new(
        crossings.Select(item => new BorderAssessmentModel(item.Id, item.Sequence, item.DepartureCountryCode, item.DestinationCountryCode, item.Status, item.SourceProvider, item.SourceUrl, item.UpdatedAtUtc)).ToArray(),
        alerts.Select(item => new RouteAlertModel(item.Id, item.AssessmentId, item.Severity, item.Title, item.Description, item.RequiredAction, item.CreatedAtUtc,
            item.AffectedCountryCode, item.SourceProvider, item.SourceUrl, item.LastVerifiedAtUtc, item.ConfidenceLevel, item.VerificationStatus)).ToArray(), generatedAtUtc);
}
