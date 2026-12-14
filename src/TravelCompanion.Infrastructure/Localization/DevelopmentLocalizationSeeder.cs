using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TravelCompanion.Domain.Localization;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Localization;

public static class DevelopmentLocalizationSeeder
{
    public static async Task SeedAsync(AppDbContext database, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (await database.LocalizationLanguages.AnyAsync(cancellationToken)) return;
        var now = timeProvider.GetUtcNow();
        database.LocalizationLanguages.AddRange(new LocalizationLanguage("ar", "Arabic", "العربية", true, now), new LocalizationLanguage("en", "English", "English", false, now));
        var ar = new Dictionary<string, Dictionary<string, string>>
        {
            ["common"] = new() { ["save"] = "حفظ", ["cancel"] = "إلغاء", ["loading"] = "جارٍ التحميل…", ["offline"] = "دون إنترنت", ["error"] = "حدث خطأ، حاول مجددًا." },
            ["navigation"] = new() { ["home"] = "لوحة الرحلة", ["trips"] = "رحلاتي", ["profile"] = "ملفك الشخصي", ["settings"] = "الإعدادات" },
            ["auth"] = new() { ["signIn"] = "تسجيل الدخول", ["signOut"] = "تسجيل الخروج", ["guest"] = "المتابعة كضيف" }
        };
        var en = new Dictionary<string, Dictionary<string, string>>
        {
            ["common"] = new() { ["save"] = "Save", ["cancel"] = "Cancel", ["loading"] = "Loading…", ["offline"] = "Offline", ["error"] = "Something went wrong. Try again." },
            ["navigation"] = new() { ["home"] = "Trip dashboard", ["trips"] = "My trips", ["profile"] = "Profile", ["settings"] = "Settings" },
            ["auth"] = new() { ["signIn"] = "Sign in", ["signOut"] = "Sign out", ["guest"] = "Continue as guest" }
        };
        AddDrafts(database, "ar", ar, now); AddDrafts(database, "en", en, now);
        database.LocalizationVersions.AddRange(new LocalizationVersion("ar", 1, JsonSerializer.Serialize(ar), now), new LocalizationVersion("en", 1, JsonSerializer.Serialize(en), now));
        await database.SaveChangesAsync(cancellationToken);
    }

    private static void AddDrafts(AppDbContext database, string languageCode, IReadOnlyDictionary<string, Dictionary<string, string>> bundle, DateTimeOffset now)
    {
        foreach (var (space, values) in bundle)
        foreach (var (key, value) in values)
            database.LocalizationResources.Add(new LocalizationResource(languageCode, space, key, value, now));
    }
}
