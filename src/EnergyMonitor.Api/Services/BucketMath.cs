using EnergyMonitor.Api.Data;
using EnergyMonitor.Api.Sources;

namespace EnergyMonitor.Api.Services;

public static class BucketMath
{
    /// <summary>Gaps longer than this are not integrated (meter offline).</summary>
    public const double MaxGapSeconds = 10;

    /// <summary>Integrates one sample held for <paramref name="seconds"/> into the bucket.</summary>
    public static void AddSample(EnergyBucket b, MeterReading r, double seconds)
    {
        if (seconds <= 0) return;
        var load = r.LoadW;
        var total = b.Seconds + seconds;
        b.AvgGridW = (b.AvgGridW * b.Seconds + r.GridW * seconds) / total;
        b.AvgPvW = (b.AvgPvW * b.Seconds + r.PvW * seconds) / total;
        b.AvgLoadW = (b.AvgLoadW * b.Seconds + load * seconds) / total;
        b.MaxLoadW = Math.Max(b.MaxLoadW, load);
        var h = seconds / 3600.0;
        b.ImportWh += Math.Max(0, r.GridW) * h;
        b.ExportWh += Math.Max(0, -r.GridW) * h;
        b.PvWh += r.PvW * h;
        b.LoadWh += load * h;
        b.SelfConsumedWh += Math.Min(r.PvW, load) * h;
        b.Seconds = total;
    }

    /// <summary>Merges <paramref name="src"/> into <paramref name="dst"/>.</summary>
    public static void Merge(EnergyBucket dst, EnergyBucket src)
    {
        var total = dst.Seconds + src.Seconds;
        if (total > 0)
        {
            dst.AvgGridW = (dst.AvgGridW * dst.Seconds + src.AvgGridW * src.Seconds) / total;
            dst.AvgPvW = (dst.AvgPvW * dst.Seconds + src.AvgPvW * src.Seconds) / total;
            dst.AvgLoadW = (dst.AvgLoadW * dst.Seconds + src.AvgLoadW * src.Seconds) / total;
        }
        dst.MaxLoadW = Math.Max(dst.MaxLoadW, src.MaxLoadW);
        dst.ImportWh += src.ImportWh;
        dst.ExportWh += src.ExportWh;
        dst.PvWh += src.PvWh;
        dst.LoadWh += src.LoadWh;
        dst.SelfConsumedWh += src.SelfConsumedWh;
        dst.Seconds = total;
    }

    public static EnergyBucket Clone(EnergyBucket b) => new()
    {
        Resolution = b.Resolution, Start = b.Start, AvgGridW = b.AvgGridW, AvgPvW = b.AvgPvW, AvgLoadW = b.AvgLoadW,
        MaxLoadW = b.MaxLoadW, ImportWh = b.ImportWh, ExportWh = b.ExportWh, PvWh = b.PvWh, LoadWh = b.LoadWh,
        SelfConsumedWh = b.SelfConsumedWh, Seconds = b.Seconds,
    };

    public static DateTime MinuteStart(DateTime utc) => new(utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, 0, DateTimeKind.Utc);
    public static DateTime HourStart(DateTime utc) => new(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, DateTimeKind.Utc);

    /// <summary>UTC instant of local midnight of the local day containing <paramref name="utc"/>.</summary>
    public static DateTime DayStart(DateTime utc, TimeZoneInfo tz) => LocalMidnightUtc(TimeZoneInfo.ConvertTimeFromUtc(utc, tz).Date, tz);

    public static DateTime LocalMidnightUtc(DateTime localDate, TimeZoneInfo tz) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate.Date, DateTimeKind.Unspecified), tz), DateTimeKind.Utc);
}
