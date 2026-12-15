namespace TravelCompanion.Application.Analytics;

public interface IActivityTracker
{
    Task TrackAsync(Guid userId, string eventType, string? entityType, string? entityId, object? metadata, CancellationToken cancellationToken);
}
