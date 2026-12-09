using TravelCompanion.Application;
using TravelCompanion.Domain;

namespace TravelCompanion.UnitTests;

public sealed class ArchitectureTests
{
    [Fact]
    public void DomainAndApplicationAssemblyMarkersAreAvailable()
    {
        Assert.NotNull(typeof(DomainAssemblyMarker).Assembly);
        Assert.NotNull(typeof(ApplicationAssemblyMarker).Assembly);
    }
}
