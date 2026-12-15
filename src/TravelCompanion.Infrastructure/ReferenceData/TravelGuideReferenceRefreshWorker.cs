using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.Administration;
using TravelCompanion.Domain.Administration;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // Background refresh is intentionally logged once per execution.
#pragma warning disable CA1873 // The imported count is only computed after a completed refresh.

/// <summary>
/// Imports official languages and international calling codes from the mledoze/countries open dataset (ODbL).
/// Payment, transport and culture guidance are not part of the dataset and keep their existing content.
/// The dataset changes rarely, so a download happens at most once per <see cref="RefreshInterval"/>,
/// even when the host restarts often.
/// </summary>
public sealed class TravelGuideReferenceRefreshWorker(IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory, ILogger<TravelGuideReferenceRefreshWorker> logger) : BackgroundService
{
    public const string ProviderName = "mledoze/countries (ODbL)";
    private const string DatasetUrl = "https://raw.githubusercontent.com/mledoze/countries/master/countries.json";
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(7);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RefreshAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(12));
        while (await timer.WaitForNextTickAsync(stoppingToken)) await RefreshAsync(stoppingToken);
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        Guid? jobId = null;
        IWorkerTelemetry? telemetry = null;
        try
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            telemetry = scope.ServiceProvider.GetRequiredService<IWorkerTelemetry>();

            var freshSince = DateTimeOffset.UtcNow - RefreshInterval;
            var recentlyCompleted = await database.ReferenceRefreshJobs.AsNoTracking().AnyAsync(job =>
                job.WorkerName == nameof(TravelGuideReferenceRefreshWorker) && job.Status == ReferenceJobStatuses.Completed && job.CompletedAtUtc >= freshSince, cancellationToken);
            if (recentlyCompleted) return;

            jobId = await telemetry.StartJobAsync(nameof(TravelGuideReferenceRefreshWorker), "CountryFactsRefresh", ProviderName, cancellationToken);
            using var response = await httpClientFactory.CreateClient("country-reference").GetAsync(DatasetUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Country dataset returned {(int)response.StatusCode}.");
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(source, cancellationToken: cancellationToken);
            var facts = CountryFactsParser.Parse(document.RootElement);

            var supported = await database.Countries.AsNoTracking().Select(country => country.Code).ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);
            var guides = await database.CountryTravelGuides.ToDictionaryAsync(guide => guide.CountryCode, StringComparer.OrdinalIgnoreCase, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var updated = 0;
            foreach (var item in facts)
            {
                if (!supported.Contains(item.CountryCode) || item.LanguageNames.Count == 0) continue;
                if (!guides.TryGetValue(item.CountryCode, out var guide))
                {
                    guide = new CountryTravelGuide(item.CountryCode, TravelGuideDefaults.Languages, TravelGuideDefaults.Payments, TravelGuideDefaults.Transport,
                        TravelGuideDefaults.CultureAr, TravelGuideDefaults.CultureEn, now, "default-guidance");
                    database.CountryTravelGuides.Add(guide);
                    guides.Add(item.CountryCode, guide);
                }
                guide.UpdateCountryFacts(JsonSerializer.Serialize(item.LanguageNames), JsonSerializer.Serialize(item.LanguageCodes), item.CallingCode, ProviderName, now);
                updated++;
            }

            if (updated == 0) throw new InvalidOperationException("The country dataset had no languages for any supported country.");
            await database.SaveChangesAsync(cancellationToken);
            await telemetry.CompleteJobAsync(jobId.Value, $"Updated official languages and calling codes for {updated} countries. Attribution: mledoze/countries (ODbL).", cancellationToken);
            logger.LogInformation("Imported official languages and calling codes for {CountryCount} countries.", updated);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            try { if (jobId.HasValue && telemetry is not null) await telemetry.FailJobAsync(jobId.Value, error, CancellationToken.None); } catch { }
            logger.LogWarning(error, "Country facts refresh failed; the previous guide data remains active.");
        }
    }
}

#pragma warning restore CA1873
#pragma warning restore CA1848
