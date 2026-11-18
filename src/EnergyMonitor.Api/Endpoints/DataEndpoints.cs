using System.Globalization;
using System.Text;
using EnergyMonitor.Api.Data;
using EnergyMonitor.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitor.Api.Endpoints;

public record SeriesPoint(DateTime Start, string Label, double AvgGridW, double AvgPvW, double AvgLoadW, double MaxLoadW,
    double ImportWh, double ExportWh, double PvWh, double LoadWh, double SelfConsumedWh);

public record Summary(DateOnly From, DateOnly To, double ImportKwh, double ExportKwh, double PvKwh, double LoadKwh,
    double SelfConsumedKwh, double SelfConsumptionPct, double AutarkyPct, double PvKwhPerKwp,
    double CostEur, double RevenueEur, double NetCostEur, double MaxLoadW);

public static class DataEndpoints
{
    public static void MapDataEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").RequireAuthorization();

        g.MapGet("/config", (EnergyOptions o) => new
        {
            o.PlantKwp, o.ContractW, o.PriceImportEurKwh, o.PriceExportEurKwh, o.TimeZone, o.Source,
        });

        g.MapGet("/live", (LiveState live) => live.Snapshot is { } s ? Results.Ok(s) : Results.NoContent());

        g.MapGet("/series", async (DateOnly from, DateOnly to, string res, AppDbContext db, TimeZoneInfo tz, CancellationToken ct) =>
        {
            if (!TryRange(from, to, res, out var error)) return Results.BadRequest(new { error });
            return Results.Ok(await QuerySeries(db, tz, from, to, res, ct));
        });

        g.MapGet("/summary", async (DateOnly from, DateOnly to, AppDbContext db, TimeZoneInfo tz, EnergyOptions o, CancellationToken ct) =>
        {
            if (!TryRange(from, to, "day", out var error)) return Results.BadRequest(new { error });
            var days = await QuerySeries(db, tz, from, to, "day", ct);
            return Results.Ok(Summarize(from, to, days, o));
        });

        g.MapGet("/export.csv", async (DateOnly from, DateOnly to, string res, AppDbContext db, TimeZoneInfo tz, CancellationToken ct) =>
        {
            if (!TryRange(from, to, res, out var error)) return Results.BadRequest(new { error });
            var rows = await QuerySeries(db, tz, from, to, res, ct);
            var sb = new StringBuilder("periodo;prelievo_kwh;immissione_kwh;produzione_kwh;consumo_kwh;autoconsumo_kwh;potenza_media_w;picco_w\n");
            var inv = CultureInfo.InvariantCulture;
            foreach (var r in rows)
                sb.Append(r.Label).Append(';')
                  .AppendJoin(';', new[] { r.ImportWh / 1000, r.ExportWh / 1000, r.PvWh / 1000, r.LoadWh / 1000, r.SelfConsumedWh / 1000 }.Select(v => v.ToString("F3", inv)))
                  .Append(';').Append(r.AvgLoadW.ToString("F0", inv)).Append(';').Append(r.MaxLoadW.ToString("F0", inv)).Append('\n');
            return Results.File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"energia_{res}_{from:yyyyMMdd}_{to:yyyyMMdd}.csv");
        });
    }

    private static bool TryRange(DateOnly from, DateOnly to, string res, out string? error)
    {
        error = null;
        var maxDays = res switch { "minute" => 7, "hour" => 93, "day" => 3660, "month" => 3660, _ => -1 };
        if (maxDays < 0) error = "res must be minute|hour|day|month";
        else if (to < from) error = "to < from";
        else if (to.DayNumber - from.DayNumber + 1 > maxDays) error = $"range too large for {res} (max {maxDays} days)";
        return error is null;
    }

    public static async Task<List<SeriesPoint>> QuerySeries(AppDbContext db, TimeZoneInfo tz, DateOnly from, DateOnly to, string res, CancellationToken ct)
    {
        var startUtc = BucketMath.LocalMidnightUtc(from.ToDateTime(TimeOnly.MinValue), tz);
        var endUtc = BucketMath.LocalMidnightUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), tz);
        var resolution = res switch { "minute" => Resolution.Minute, "hour" => Resolution.Hour, _ => Resolution.Day };

        var buckets = await db.Buckets.AsNoTracking()
            .Where(b => b.Resolution == resolution && b.Start >= startUtc && b.Start < endUtc)
            .OrderBy(b => b.Start)
            .ToListAsync(ct);

        if (res == "month")
        {
            buckets = buckets
                .GroupBy(b => { var l = TimeZoneInfo.ConvertTimeFromUtc(b.Start, tz); return new DateTime(l.Year, l.Month, 1); })
                .Select(grp =>
                {
                    var m = new EnergyBucket { Resolution = Resolution.Day, Start = BucketMath.LocalMidnightUtc(grp.Key, tz) };
                    foreach (var b in grp) BucketMath.Merge(m, b);
                    return m;
                }).ToList();
        }

        return buckets.Select(b => new SeriesPoint(b.Start, Label(b.Start, res, tz), b.AvgGridW, b.AvgPvW, b.AvgLoadW, b.MaxLoadW,
            b.ImportWh, b.ExportWh, b.PvWh, b.LoadWh, b.SelfConsumedWh)).ToList();
    }

    private static string Label(DateTime utc, string res, TimeZoneInfo tz)
    {
        var l = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
        return res switch
        {
            "minute" or "hour" => l.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            "month" => l.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            _ => l.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
    }

    public static Summary Summarize(DateOnly from, DateOnly to, IReadOnlyList<SeriesPoint> days, EnergyOptions o)
    {
        double imp = days.Sum(d => d.ImportWh) / 1000, exp = days.Sum(d => d.ExportWh) / 1000, pv = days.Sum(d => d.PvWh) / 1000;
        double load = days.Sum(d => d.LoadWh) / 1000, self = days.Sum(d => d.SelfConsumedWh) / 1000;
        double cost = imp * o.PriceImportEurKwh, revenue = exp * o.PriceExportEurKwh;
        return new Summary(from, to, imp, exp, pv, load, self,
            pv > 0 ? self / pv * 100 : 0, load > 0 ? self / load * 100 : 0, o.PlantKwp > 0 ? pv / o.PlantKwp : 0,
            cost, revenue, cost - revenue, days.Count == 0 ? 0 : days.Max(d => d.MaxLoadW));
    }
}
