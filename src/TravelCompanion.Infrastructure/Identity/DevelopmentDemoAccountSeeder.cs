using System.Security.Cryptography;
using TravelCompanion.Domain.Identity;
using TravelCompanion.Domain.Administration;
using TravelCompanion.Domain.Profiles;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Identity;

public static class DevelopmentDemoAccountSeeder
{
    private const string AdminEmail = "admin@travel-companion.local";

    public static async Task SeedAsync(AppDbContext database, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (database.Users.Any(user => user.Email == AdminEmail)) return;

        var now = timeProvider.GetUtcNow();
        var user = new User(Guid.NewGuid(), AdminEmail, HashPassword("admin"), now);
        user.VerifyEmail(now);
        user.AssignRole(AdminRoles.Admin, now);
        var profile = new Profile(Guid.NewGuid(), "Admin", "Demo", "AE", "SY", "ar", "USD", "24", false, null, null, null, now);
        profile.AssignUser(user.Id);
        database.Users.Add(user);
        database.Profiles.Add(profile);
        await database.SaveChangesAsync(cancellationToken);
    }

    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210000, HashAlgorithmName.SHA512, 32);
        return $"v1.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }
}
