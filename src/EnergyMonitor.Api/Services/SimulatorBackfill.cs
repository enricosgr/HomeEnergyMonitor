using EnergyMonitor.Api.Data;
using EnergyMonitor.Api.Sources;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitor.Api.Services;

/// <summary>Demo only: when the simulator is used on an empty database, fill it with synthetic history.</summary>
public static class SimulatorBackfill
{
    public static async Task RunAsync(AppDbContext db, EnergyOptions o, TimeZoneInfo tz, ILogger log, CancellationToken ct = default)
    {
        if (o.SimulatorBackfillDays <= 0 || await db.Buckets.AnyAsync(ct)) return;
        log.LogInformation("Backfilling {Days} days of simulated history...", o.SimulatorBackfillDays);

        var rng = new Random(42);
        var end = BucketMath.MinuteStart(DateTime.UtcNow);
        var start = BucketMath.DayStart(end.AddDays(-o.SimulatorBackfillDays), tz);
        var minuteFrom = end.AddDays(-2);
        const int step = 60;
        var buckets = new Dictionary<(Resolution, DateTime), EnergyBucket>();
        double cloud = 1;
        DateTime currentDay = default;

        EnergyBucket Get(Resolution res, DateTime s) =>
            buckets.TryGetValue((res, s), out var b) ? b : buckets[(res, s)] = new EnergyBucket { Resolution = res, Start = s };

        for (var t = start; t < end; t = t.AddSeconds(step))
        {
            var day = BucketMath.DayStart(t, tz);
            if (day != currentDay)
            {
                currentDay = day;
                var winter = Math.Cos((TimeZoneInfo.ConvertTimeFromUtc(t, tz).DayOfYear - 172) / 365.0 * 2 * Math.PI) < 0;
                cloud = rng.NextDouble() < (winter ? 0.45 : 0.2) ? 0.15 + rng.NextDouble() * 0.4 : 0.8 + rng.NextDouble() * 0.2;
            }
            var pv = SimulatorSource.Pv(t, o.PlantKwp, tz, Math.Clamp(cloud + (rng.NextDouble() - 0.5) * 0.15, 0.05, 1));
            var load = SimulatorSource.Load(t, tz, rng) + (rng.NextDouble() < 0.12 ? 1500 * rng.NextDouble() : 0);
            var r = new MeterReading(t, load - pv, pv);
            BucketMath.AddSample(Get(Resolution.Hour, BucketMath.HourStart(t)), r, step);
            BucketMath.AddSample(Get(Resolution.Day, day), r, step);
            if (t >= minuteFrom) BucketMath.AddSample(Get(Resolution.Minute, t), r, step);
        }

        db.Buckets.AddRange(buckets.Values);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        log.LogInformation("Backfill done: {Count} buckets", buckets.Count);
    }
}
