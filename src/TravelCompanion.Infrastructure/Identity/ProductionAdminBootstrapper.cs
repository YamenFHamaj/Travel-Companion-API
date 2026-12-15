using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TravelCompanion.Domain.Administration;
using TravelCompanion.Domain.Identity;
using TravelCompanion.Domain.Profiles;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Identity;

/// <summary>Creates or promotes one explicitly configured production administrator; no default credential is ever used.</summary>
public static class ProductionAdminBootstrapper
{
    public static async Task ApplyAsync(AppDbContext database, IConfiguration configuration, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var email = configuration["Administration:BootstrapAdminEmail"]?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email)) return;
        var now = timeProvider.GetUtcNow();
        var existing = await database.Users.SingleOrDefaultAsync(user => user.Email == email, cancellationToken);
        if (existing is not null)
        {
            if (existing.Role != AdminRoles.Admin) { existing.AssignRole(AdminRoles.Admin, now); await database.SaveChangesAsync(cancellationToken); }
            return;
        }

        var password = configuration["Administration:BootstrapAdminPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;
        if (password.Length < 12) throw new InvalidOperationException("Administration:BootstrapAdminPassword must be at least 12 characters.");

        var user = new User(Guid.NewGuid(), email, HashPassword(password), now);
        user.VerifyEmail(now); user.AssignRole(AdminRoles.Admin, now);
        var profile = new Profile(Guid.NewGuid(), "Platform", "Admin", "AE", "AE", "en", "USD", "24", false, null, null, null, now);
        profile.AssignUser(user.Id);
        database.Users.Add(user); database.Profiles.Add(profile);
        await database.SaveChangesAsync(cancellationToken);
    }

    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210000, HashAlgorithmName.SHA512, 32);
        return $"v1.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }
}
