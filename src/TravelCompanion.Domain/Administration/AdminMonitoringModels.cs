namespace TravelCompanion.Domain.Administration;

public static class AdminRoles
{
    public const string Traveler = "Traveler";
    public const string ReadOnly = "ReadOnly";
    public const string DataManager = "DataManager";
    public const string Admin = "Admin";
    public const string SuperAdmin = "SuperAdmin";
}

public static class ReferenceJobStatuses
{
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Skipped = "Skipped";
}

public sealed class WorkerInstance
{
    private WorkerInstance() { }
    public WorkerInstance(string id, string name, string version, DateTimeOffset now)
    { Id = id; Name = name; Version = version; StartedAtUtc = now; LastHeartbeatAtUtc = now; LastActivityAtUtc = now; Status = "Running"; }

    public string Id { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Version { get; private set; } = string.Empty;
    public string Status { get; private set; } = "Running";
    public DateTimeOffset StartedAtUtc { get; private set; }
    public DateTimeOffset LastHeartbeatAtUtc { get; private set; }
    public DateTimeOffset LastActivityAtUtc { get; private set; }
    public string? LastActivity { get; private set; }

    /// <summary>Alive signal between jobs; keeps the last activity as it was.</summary>
    public void Beat(DateTimeOffset now) { Status = "Running"; LastHeartbeatAtUtc = now; }
    public void Heartbeat(string? activity, DateTimeOffset now)
    { Status = "Running"; LastHeartbeatAtUtc = now; LastActivityAtUtc = now; LastActivity = activity; }
}

public sealed class WorkerHeartbeat
{
    private WorkerHeartbeat() { }
    public WorkerHeartbeat(Guid id, string workerInstanceId, DateTimeOffset occurredAtUtc, string? activity)
    { Id = id; WorkerInstanceId = workerInstanceId; OccurredAtUtc = occurredAtUtc; Activity = activity; }
    public Guid Id { get; private set; }
    public string WorkerInstanceId { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public string? Activity { get; private set; }
}

public sealed class ReferenceRefreshJob
{
    private ReferenceRefreshJob() { }
    public ReferenceRefreshJob(Guid id, string workerName, string jobType, string provider, string correlationId, DateTimeOffset createdAtUtc)
    { Id = id; WorkerName = workerName; JobType = jobType; Provider = provider; CorrelationId = correlationId; CreatedAtUtc = createdAtUtc; Status = ReferenceJobStatuses.Running; Attempt = 1; MaximumRetries = 3; StartedAtUtc = createdAtUtc; }

    public Guid Id { get; private set; }
    public string WorkerName { get; private set; } = string.Empty;
    public string JobType { get; private set; } = string.Empty;
    public string Provider { get; private set; } = string.Empty;
    public string CorrelationId { get; private set; } = string.Empty;
    public string Status { get; private set; } = ReferenceJobStatuses.Running;
    public int Attempt { get; private set; }
    public int MaximumRetries { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public string? ResultSummary { get; private set; }
    public string? ErrorMessage { get; private set; }

    public void Complete(string summary, DateTimeOffset now)
    { Status = ReferenceJobStatuses.Completed; ResultSummary = summary; CompletedAtUtc = now; ErrorMessage = null; }
    public void Fail(string message, DateTimeOffset now)
    { Status = ReferenceJobStatuses.Failed; ErrorMessage = message.Length > 2000 ? message[..2000] : message; CompletedAtUtc = now; }
    public void Skip(string summary, DateTimeOffset now)
    { Status = ReferenceJobStatuses.Skipped; ResultSummary = summary; CompletedAtUtc = now; }
}

public sealed class AdminAuditLog
{
    private AdminAuditLog() { }
    public AdminAuditLog(Guid id, Guid? actorUserId, string action, string targetType, string targetId, DateTimeOffset createdAtUtc, string? detail = null)
    { Id = id; ActorUserId = actorUserId; Action = action; TargetType = targetType; TargetId = targetId; CreatedAtUtc = createdAtUtc; Detail = detail; }
    public Guid Id { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string TargetType { get; private set; } = string.Empty;
    public string TargetId { get; private set; } = string.Empty;
    public string? Detail { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
}
