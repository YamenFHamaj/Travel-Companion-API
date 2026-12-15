namespace TravelCompanion.Application.BorderRisk;

public sealed record RoutePoint(decimal Latitude, decimal Longitude);
public sealed record RouteRequest(RoutePoint Origin, RoutePoint Destination, string TravelMode);
public sealed record RouteProviderResult(bool IsAvailable, string ProviderName, string? EncodedPolyline, string? Reason);
public interface IRouteProvider { Task<RouteProviderResult> GetRouteAsync(RouteRequest request, CancellationToken cancellationToken); }
public interface IBorderCrossingDetectionService { Task<IReadOnlyList<BorderAssessmentModel>> DetectAsync(Guid tripId, CancellationToken cancellationToken); }
