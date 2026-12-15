using Microsoft.EntityFrameworkCore;
using TravelCompanion.Application.BorderRisk;
using TravelCompanion.Domain.BorderRisk;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.BorderRisk;

/// <summary>Creates only explicit, safe assessments from ordered trip destinations. Exact checkpoints require a configured route provider.</summary>
public sealed class RouteRiskAssessmentService(AppDbContext database, TimeProvider timeProvider) : IRouteRiskAssessmentService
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
        for (var index = 1; index < destinations.Count; index++)
        {
            var previous = destinations[index - 1]; var next = destinations[index];
            if (string.Equals(previous.CountryCode, next.CountryCode, StringComparison.OrdinalIgnoreCase)) continue;
            var assessment = new RouteBorderAssessment(Guid.NewGuid(), tripId, assessments.Count + 1, previous.CountryCode, next.CountryCode, BorderAssessmentStatuses.Unknown, now);
            assessments.Add(assessment);
            alerts.Add(new RouteAlert(Guid.NewGuid(), tripId, assessment.Id, RouteAlertSeverities.Unknown,
                "Border crossing needs verification", "This itinerary crosses an international border, but no licensed route or border-information provider is configured to confirm a checkpoint or entry requirements.",
                "Confirm the route, border checkpoint, entry and transit rules with official authorities or a licensed travel-requirements provider.", now));
        }
        database.RouteBorderAssessments.AddRange(assessments); database.RouteAlerts.AddRange(alerts); await database.SaveChangesAsync(cancellationToken);
        return ToResult(assessments, alerts, now);
    }

    private static RouteBorderAssessmentResult ToResult(IEnumerable<RouteBorderAssessment> crossings, IEnumerable<RouteAlert> alerts, DateTimeOffset generatedAtUtc) => new(
        crossings.Select(item => new BorderAssessmentModel(item.Id, item.Sequence, item.DepartureCountryCode, item.DestinationCountryCode, item.Status, item.SourceProvider, item.SourceUrl, item.UpdatedAtUtc)).ToArray(),
        alerts.Select(item => new RouteAlertModel(item.Id, item.AssessmentId, item.Severity, item.Title, item.Description, item.RequiredAction, item.CreatedAtUtc)).ToArray(), generatedAtUtc);
}
