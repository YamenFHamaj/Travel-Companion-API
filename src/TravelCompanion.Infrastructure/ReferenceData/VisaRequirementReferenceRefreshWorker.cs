using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.Administration;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // Background refresh is intentionally logged once per execution.
#pragma warning disable CA1873 // The imported count is only computed after a completed refresh.

/// <summary>
/// Imports only Visa Map records that cite a tier-1 government URL. The dataset is attributed as required by its
/// licence, and retained records remain SourceCited rather than Verified until a current official or licensed feed exists.
/// </summary>
public sealed class VisaRequirementReferenceRefreshWorker(IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory, ILogger<VisaRequirementReferenceRefreshWorker> logger) : BackgroundService
{
    private const string DatasetUrl = "https://visamap.app/data/visa-requirements.json";
    private const string ProviderName = "Visa Map open data (tier-1 government links)";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RefreshAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(12));
        while (await timer.WaitForNextTickAsync(stoppingToken)) await RefreshAsync(stoppingToken);
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var telemetry = scope.ServiceProvider.GetRequiredService<IWorkerTelemetry>();
        Guid? jobId = null;
        try
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            jobId = await telemetry.StartJobAsync(nameof(VisaRequirementReferenceRefreshWorker), "VisaRequirementReferenceRefresh", ProviderName, cancellationToken);
            using var response = await httpClientFactory.CreateClient("visa-requirements").GetAsync(DatasetUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Visa reference dataset returned {(int)response.StatusCode}.");
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(source, cancellationToken: cancellationToken);
            if (!document.RootElement.TryGetProperty("records", out var records) || records.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("Visa reference dataset does not contain a records array.");

            var existing = await database.VisaRequirements.ToDictionaryAsync(item => $"{item.NationalityCode}:{item.DestinationCode}", StringComparer.OrdinalIgnoreCase, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var imported = 0;
            foreach (var record in records.EnumerateArray())
            {
                if (!IsTierOneGovernmentRecord(record)) continue;
                var nationality = ReadCode(record, "passport_iso2");
                var destination = ReadCode(record, "destination_iso2");
                var status = ReadText(record, "status");
                var sourceUrl = ReadText(record, "source_url");
                if (nationality.Length != 2 || destination.Length != 2 || string.IsNullOrWhiteSpace(status) || string.IsNullOrWhiteSpace(sourceUrl)) continue;
                var lastVerified = TryReadDate(record, "last_verified");
                const string notesAr = "بيانات مرجعية مرتبطة بمصدر حكومي؛ تحقّق من الرابط الرسمي قبل السفر.";
                const string notesEn = "Reference data linked to a government source; verify the official link before travel.";
                var key = $"{nationality}:{destination}";
                if (existing.TryGetValue(key, out var requirement))
                    requirement.Update(status, notesAr, notesEn, now, ProviderName, sourceUrl, lastVerified, "SourceTier1", "SourceCited");
                else
                {
                    requirement = new VisaRequirement(nationality, destination, status, notesAr, notesEn, now, ProviderName, sourceUrl, lastVerified, "SourceTier1", "SourceCited");
                    database.VisaRequirements.Add(requirement);
                    existing.Add(key, requirement);
                }
                imported++;
            }

            if (imported == 0) throw new InvalidOperationException("The visa reference dataset had no eligible tier-1 government records.");
            await database.SaveChangesAsync(cancellationToken);
            await telemetry.CompleteJobAsync(jobId.Value, $"Imported {imported} government-linked visa reference records. Attribution: visamap.app.", cancellationToken);
            logger.LogInformation("Imported {RecordCount} government-linked visa reference records from Visa Map.", imported);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            try { if (jobId.HasValue) await telemetry.FailJobAsync(jobId.Value, error, CancellationToken.None); } catch { }
            logger.LogWarning(error, "Visa-reference refresh failed; the previous database snapshot remains active.");
        }
    }

    private static bool IsTierOneGovernmentRecord(JsonElement record) =>
        record.TryGetProperty("source_tier", out var tier) && tier.ValueKind == JsonValueKind.Number && tier.GetInt32() == 1 &&
        (!record.TryGetProperty("wikipedia_derived", out var wikipedia) || wikipedia.ValueKind != JsonValueKind.True);

    private static string ReadText(JsonElement record, string property) =>
        record.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() ?? string.Empty : string.Empty;

    private static string ReadCode(JsonElement record, string property) => ReadText(record, property).ToUpperInvariant();

    private static DateTimeOffset? TryReadDate(JsonElement record, string property) =>
        record.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String && DateOnly.TryParse(value.GetString(), out var date)
            ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))
            : null;
}

#pragma warning restore CA1848
#pragma warning restore CA1873
