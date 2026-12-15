namespace TravelCompanion.Infrastructure.Places;

public static class GeoDistance
{
    private const double EarthRadiusKm = 6371.0088;
    private const double KilometersPerDegree = 111.32;

    public static double Kilometers(decimal fromLatitude, decimal fromLongitude, decimal toLatitude, decimal toLongitude)
    {
        static double Radians(decimal degrees) => (double)degrees * Math.PI / 180;
        var latitudeDelta = Radians(toLatitude - fromLatitude);
        var longitudeDelta = Radians(toLongitude - fromLongitude);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2) + Math.Cos(Radians(fromLatitude)) * Math.Cos(Radians(toLatitude)) * Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>A latitude/longitude box that contains every point within the radius, for an index-friendly first filter.</summary>
    public static (decimal MinLatitude, decimal MaxLatitude, decimal MinLongitude, decimal MaxLongitude) BoundingBox(decimal latitude, decimal longitude, decimal radiusKm)
    {
        var latitudeDelta = (double)radiusKm / KilometersPerDegree;
        var longitudeDelta = (double)radiusKm / (KilometersPerDegree * Math.Max(0.05, Math.Cos((double)latitude * Math.PI / 180)));
        return (
            Math.Max(-90m, latitude - (decimal)latitudeDelta),
            Math.Min(90m, latitude + (decimal)latitudeDelta),
            Math.Max(-180m, longitude - (decimal)longitudeDelta),
            Math.Min(180m, longitude + (decimal)longitudeDelta));
    }
}
