namespace EnergyMonitor.Api.Sources;

/// <summary>Realistic fake data: solar bell curve with clouds + household base load and random appliances.</summary>
public class SimulatorSource(EnergyOptions options, TimeZoneInfo tz) : IMeterSource
{
    private readonly Random _rng = new();
    private double _cloud = 1.0;
    private double _appliance;
    private int _applianceLeft;

    public string Name => "simulator";

    public Task<MeterReading> ReadAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        _cloud = Math.Clamp(_cloud + (_rng.NextDouble() - 0.5) * 0.05, 0.3, 1.0);
        if (_applianceLeft-- <= 0)
        {
            _appliance = _rng.NextDouble() < 0.3 ? 800 + _rng.NextDouble() * 1800 : 0;
            _applianceLeft = _rng.Next(30, 600);
        }
        var pv = Pv(now, options.PlantKwp, tz, _cloud);
        var load = Load(now, tz, _rng) + _appliance;
        return Task.FromResult(new MeterReading(now, load - pv, pv));
    }

    /// <summary>Deterministic-ish PV model, also used for history backfill.</summary>
    public static double Pv(DateTime utc, double kwp, TimeZoneInfo tz, double cloud)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
        var doy = local.DayOfYear;
        // Day length from ~9h (Dec) to ~15.5h (Jun) in northern Italy.
        var season = Math.Cos((doy - 172) / 365.0 * 2 * Math.PI);
        var dayLen = 12.25 + 3.25 * season;
        var noon = 12.5 + (local.IsDaylightSavingTime() ? 1 : 0);
        var hour = local.Hour + local.Minute / 60.0 + local.Second / 3600.0;
        var x = (hour - noon) / (dayLen / 2);
        if (Math.Abs(x) >= 1) return 0;
        var peak = kwp * 1000 * (0.55 + 0.25 * season);
        return Math.Max(0, peak * Math.Pow(Math.Cos(x * Math.PI / 2), 1.5) * cloud);
    }

    public static double Load(DateTime utc, TimeZoneInfo tz, Random rng)
    {
        var h = TimeZoneInfo.ConvertTimeFromUtc(utc, tz).Hour;
        var baseLoad = h switch
        {
            < 6 => 180, < 8 => 600, < 12 => 350, < 14 => 900, < 18 => 400, < 22 => 1100, _ => 400
        };
        return baseLoad + rng.NextDouble() * 120;
    }
}
