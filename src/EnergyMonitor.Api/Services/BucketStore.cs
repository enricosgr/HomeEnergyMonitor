using EnergyMonitor.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitor.Api.Services;

/// <summary>Persists a finished minute bucket and rolls it up into its hour and day buckets.</summary>
public static class BucketStore
{
    public static async Task SaveMinuteAsync(AppDbContext db, EnergyBucket minute, TimeZoneInfo tz, CancellationToken ct)
    {
        minute.Resolution = Resolution.Minute;
        var existing = await db.Buckets.FindAsync([Resolution.Minute, minute.Start], ct);
        if (existing is null) db.Buckets.Add(minute); else BucketMath.Merge(existing, minute);

        await RollUp(db, Resolution.Hour, BucketMath.HourStart(minute.Start), minute, ct);
        await RollUp(db, Resolution.Day, BucketMath.DayStart(minute.Start, tz), minute, ct);
        await db.SaveChangesAsync(ct);
    }

    private static async Task RollUp(AppDbContext db, Resolution res, DateTime start, EnergyBucket src, CancellationToken ct)
    {
        var b = await db.Buckets.FindAsync([res, start], ct);
        if (b is null)
        {
            b = new EnergyBucket { Resolution = res, Start = start };
            db.Buckets.Add(b);
        }
        BucketMath.Merge(b, src);
    }

    public static Task<int> PruneMinutesAsync(AppDbContext db, int retentionDays, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);
        return db.Buckets.Where(b => b.Resolution == Resolution.Minute && b.Start < cutoff).ExecuteDeleteAsync(ct);
    }
}
