using Microsoft.EntityFrameworkCore;
using TravelCompanion.Domain.Profiles;
using TravelCompanion.Domain.Identity;

namespace TravelCompanion.Infrastructure.Persistence;

/// <summary>
/// Database boundary for the modular monolith.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<ProfilePreference> ProfilePreferences => Set<ProfilePreference>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuthToken> AuthTokens => Set<AuthToken>();
    public DbSet<VerificationCode> VerificationCodes => Set<VerificationCode>();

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
            entity.HasIndex(profile => profile.UserId).IsUnique();
            entity.HasMany(profile => profile.Preferences)
                .WithOne()
                .HasForeignKey(preference => preference.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(254).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
            entity.HasIndex(user => user.Email).IsUnique();
        });

        modelBuilder.Entity<AuthToken>(entity =>
        {
            entity.ToTable("auth_tokens");
            entity.HasKey(token => token.Id);
            entity.Property(token => token.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(token => token.TokenHash).IsUnique();
            entity.HasIndex(token => new { token.UserId, token.ExpiresAtUtc });
        });

        modelBuilder.Entity<VerificationCode>(entity =>
        {
            entity.ToTable("verification_codes");
            entity.HasKey(code => code.Id);
            entity.Property(code => code.CodeHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(code => new { code.UserId, code.Purpose, code.ExpiresAtUtc });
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
