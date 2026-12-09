using Microsoft.EntityFrameworkCore;
using TravelCompanion.Domain.Profiles;

namespace TravelCompanion.Infrastructure.Persistence;

/// <summary>
/// Database boundary for the modular monolith.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<ProfilePreference> ProfilePreferences => Set<ProfilePreference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Profile>(entity =>
        {
            entity.ToTable("profiles");
            entity.HasKey(profile => profile.Id);
            entity.Property(profile => profile.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(profile => profile.LastName).HasMaxLength(100).IsRequired();
            entity.Property(profile => profile.CountryOfResidenceCode).HasMaxLength(2).IsRequired();
            entity.Property(profile => profile.NationalityCode).HasMaxLength(2).IsRequired();
            entity.Property(profile => profile.PreferredLanguage).HasMaxLength(10).IsRequired();
            entity.Property(profile => profile.PreferredCurrency).HasMaxLength(3).IsRequired();
            entity.Property(profile => profile.TimeFormat).HasMaxLength(2).IsRequired();
            entity.Property(profile => profile.EmergencyWhatsApp).HasMaxLength(32);
            entity.Property(profile => profile.EmergencyEmail).HasMaxLength(254);
            entity.Property(profile => profile.EmergencyMessageTemplate).HasMaxLength(1000);
            entity.HasMany(profile => profile.Preferences)
                .WithOne()
                .HasForeignKey(preference => preference.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProfilePreference>(entity =>
        {
            entity.ToTable("profile_preferences");
            entity.HasKey(preference => preference.Id);
            entity.Property(preference => preference.Category).HasMaxLength(50).IsRequired();
            entity.Property(preference => preference.Value).HasMaxLength(120).IsRequired();
            entity.HasIndex(preference => new { preference.ProfileId, preference.Category, preference.Value }).IsUnique();
        });
    }
}
