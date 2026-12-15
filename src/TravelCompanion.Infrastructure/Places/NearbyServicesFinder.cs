using TravelCompanion.Application.Places;

namespace TravelCompanion.Infrastructure.Places;

/// <summary>Live Google results around a stop. Without a Google key it reports itself unavailable so the app can fall back to map links.</summary>
public sealed class NearbyServicesFinder(IGooglePlacesClient google) : INearbyServicesFinder
{
    public async Task<NearbyServicesResult> FindAsync(NearbyServiceKind kind, decimal latitude, decimal longitude, string language, CancellationToken cancellationToken)
    {
        if (!google.IsConfigured) return new NearbyServicesResult(false, "google", []);
        var places = await google.SearchNearbyAsync(kind, latitude, longitude, language, cancellationToken);
        return new NearbyServicesResult(true, "google", places);
    }
}
