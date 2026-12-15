using System.Text.Json;
using TravelCompanion.Application.Analytics;
using TravelCompanion.Domain.Analytics;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Analytics;

public sealed class ActivityTracker(AppDbContext database, TimeProvider timeProvider) : IActivityTracker
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task TrackAsync(Guid userId, string eventType, string? entityType, string? entityId, object? metadata, CancellationToken cancellationToken)
    {
        // Event metadata is caller-controlled and limited to low-cardinality operational facts.
        var metadataJson = metadata is null ? "{}" : JsonSerializer.Serialize(metadata, JsonOptions);
        database.ActivityEvents.Add(new ActivityEvent(Guid.NewGuid(), userId, eventType, entityType, entityId, metadataJson, timeProvider.GetUtcNow()));
        await database.SaveChangesAsync(cancellationToken);
    }
}
