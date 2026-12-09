using Microsoft.EntityFrameworkCore;

namespace TravelCompanion.Infrastructure.Persistence;

/// <summary>
/// Database boundary for the modular monolith. Sprint 1 deliberately contains no business DbSets.
/// Future modules own their entities and mappings in this project.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
}
