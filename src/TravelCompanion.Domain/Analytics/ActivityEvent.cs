namespace TravelCompanion.Domain.Analytics;

/// <summary>
/// A deliberately small, privacy-safe record of a meaningful user action.
/// It never contains email addresses, tokens, IP addresses, or free-form user input.
/// </summary>
public sealed class ActivityEvent
{
    private ActivityEvent() { }

    public ActivityEvent(Guid id, Guid userId, string eventType, string? entityType, string? entityId, string metadataJson, DateTimeOffset occurredAtUtc)
    {
        Id = id;
        UserId = userId;
        EventType = eventType;
        EntityType = entityType;
        EntityId = entityId;
        MetadataJson = metadataJson;
        OccurredAtUtc = occurredAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string? EntityType { get; private set; }
    public string? EntityId { get; private set; }
    public string MetadataJson { get; private set; } = "{}";
    public DateTimeOffset OccurredAtUtc { get; private set; }
}

public static class ActivityEventTypes
{
    public const string UserRegistered = "UserRegistered";
    public const string UserLoggedIn = "UserLoggedIn";
    public const string TripCreated = "TripCreated";
    public const string TripUpdated = "TripUpdated";
    public const string ItineraryGenerated = "ItineraryGenerated";
    public const string ItineraryStopAdded = "ItineraryStopAdded";
    public const string ItineraryStopRemoved = "ItineraryStopRemoved";
    public const string BudgetUpdated = "BudgetUpdated";
    public const string SmartPlannerUsed = "SmartPlannerUsed";
}
