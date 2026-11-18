using EnergyMonitor.Api.Data;
using EnergyMonitor.Api.Hubs;
using EnergyMonitor.Api.Sources;
using Microsoft.AspNetCore.SignalR;

namespace EnergyMonitor.Api.Services;

/// <summary>Polls the meter, pushes live readings via SignalR and stores minute/hour/day aggregates.</summary>
public class CollectorService(
    IMeterSource source, LiveState live, IServiceScopeFactory scopes, IHubContext<LiveHub> hub,
    EnergyOptions options, TimeZoneInfo tz, ILogger<CollectorService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        EnergyBucket? minute = null;
        EnergyBucket today = await LoadTodayAsync(ct);
        MeterReading? last = null;
        var lastPrune = DateTime.MinValue;
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(options.PollIntervalMs));

        do
        {
            MeterReading r;
            try { r = await source.ReadAsync(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                log.LogWarning("Read from {Source} failed: {Message}", source.Name, ex.Message);
                live.MarkOffline();
                last = null;
                continue;
            }

            var minuteStart = BucketMath.MinuteStart(r.TimestampUtc);
            if (minute is not null && minute.Start != minuteStart)
            {
                await PersistAsync(minute, ct);
                minute = null;
            }
            minute ??= new EnergyBucket { Resolution = Resolution.Minute, Start = minuteStart };

            var dayStart = BucketMath.DayStart(r.TimestampUtc, tz);
            if (today.Start != dayStart) today = new EnergyBucket { Resolution = Resolution.Day, Start = dayStart };

            if (last is not null)
            {
                var dt = (r.TimestampUtc - last.TimestampUtc).TotalSeconds;
                if (dt <= BucketMath.MaxGapSeconds)
                {
                    BucketMath.AddSample(minute, r, dt);
                    BucketMath.AddSample(today, r, dt);
                }
            }
            last = r;

            var band = TariffBands.For(TimeZoneInfo.ConvertTimeFromUtc(r.TimestampUtc, tz));
            var snap = live.Update(r, today, band, source.Name);
            await hub.Clients.All.SendAsync("reading", snap, ct);

            if (DateTime.UtcNow - lastPrune > TimeSpan.FromHours(6))
            {
                lastPrune = DateTime.UtcNow;
                await PruneAsync(ct);
            }
        } while (await timer.WaitForNextTickAsync(ct));

        if (minute is not null) await PersistAsync(minute, CancellationToken.None);
    }

    private async Task<EnergyBucket> LoadTodayAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var start = BucketMath.DayStart(DateTime.UtcNow, tz);
        var b = await db.Buckets.FindAsync([Resolution.Day, start], ct);
        return b is null ? new EnergyBucket { Resolution = Resolution.Day, Start = start } : BucketMath.Clone(b);
    }

    private async Task PersistAsync(EnergyBucket minute, CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await BucketStore.SaveMinuteAsync(db, minute, tz, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Failed to persist minute {Start}", minute.Start);
        }
    }

    private async Task PruneAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var n = await BucketStore.PruneMinutesAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), options.MinuteRetentionDays, ct);
            if (n > 0) log.LogInformation("Pruned {Count} old minute buckets", n);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Prune failed");
        }
    }
}
