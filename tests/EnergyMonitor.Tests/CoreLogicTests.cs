using EnergyMonitor.Api;
using EnergyMonitor.Api.Data;
using EnergyMonitor.Api.Services;
using EnergyMonitor.Api.Sources;

namespace EnergyMonitor.Tests;

public class CoreLogicTests
{
    private static readonly TimeZoneInfo Rome = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    [Fact]
    public void AddSample_SplitsImportExportAndSelfConsumption()
    {
        var b = new EnergyBucket();
        BucketMath.AddSample(b, new MeterReading(DateTime.UtcNow, GridW: 1000, PvW: 500), 3600); // load 1500
        BucketMath.AddSample(b, new MeterReading(DateTime.UtcNow, GridW: -1000, PvW: 1500), 3600); // load 500, export 1000

        Assert.Equal(1000, b.ImportWh, 6);
        Assert.Equal(1000, b.ExportWh, 6);
        Assert.Equal(2000, b.PvWh, 6);
        Assert.Equal(2000, b.LoadWh, 6);
        Assert.Equal(1000, b.SelfConsumedWh, 6); // 500 + 500
        Assert.Equal(1000, b.AvgLoadW, 6);
        Assert.Equal(1500, b.MaxLoadW, 6);
    }

    [Fact]
    public void Merge_IsWeightedBySeconds()
    {
        var a = new EnergyBucket { AvgLoadW = 100, Seconds = 30, LoadWh = 1 };
        var b = new EnergyBucket { AvgLoadW = 400, Seconds = 90, LoadWh = 2 };
        BucketMath.Merge(a, b);
        Assert.Equal(325, a.AvgLoadW, 6);
        Assert.Equal(120, a.Seconds);
        Assert.Equal(3, a.LoadWh);
    }

    [Fact]
    public void DayStart_IsLocalMidnight_AcrossDst()
    {
        // Summer: local midnight = 22:00 UTC of previous day; winter: 23:00 UTC.
        Assert.Equal(new DateTime(2026, 7, 9, 22, 0, 0, DateTimeKind.Utc), BucketMath.DayStart(new DateTime(2026, 7, 10, 5, 0, 0, DateTimeKind.Utc), Rome));
        Assert.Equal(new DateTime(2026, 1, 9, 23, 0, 0, DateTimeKind.Utc), BucketMath.DayStart(new DateTime(2026, 1, 10, 5, 0, 0, DateTimeKind.Utc), Rome));
        Assert.Equal(new DateTime(2026, 1, 10, 23, 0, 0, DateTimeKind.Utc), BucketMath.DayStart(new DateTime(2026, 1, 10, 23, 30, 0, DateTimeKind.Utc), Rome));
    }

    [Theory]
    [InlineData("2026-11-18 10:00", "F1")] // Wednesday
    [InlineData("2026-11-18 07:30", "F2")]
    [InlineData("2026-11-18 20:00", "F2")]
    [InlineData("2026-11-18 23:30", "F3")]
    [InlineData("2026-11-21 10:00", "F2")] // Saturday
    [InlineData("2026-11-22 10:00", "F3")] // Sunday
    [InlineData("2026-12-08 10:00", "F3")] // Immacolata
    [InlineData("2026-04-06 10:00", "F3")] // Pasquetta 2026
    public void TariffBands_FollowArera(string local, string band) =>
        Assert.Equal(band, TariffBands.For(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void ModbusDecode_HandlesTypesAndWordOrder()
    {
        Assert.Equal(-2, ModbusMeterSource.Decode([0xFFFF, 0xFFFE], new RegisterOptions { Type = "int32" }));
        Assert.Equal(-2, ModbusMeterSource.Decode([0xFFFE, 0xFFFF], new RegisterOptions { Type = "int32", WordSwap = true }));
        Assert.Equal(1.5, ModbusMeterSource.Decode([0x3FC0, 0x0000], new RegisterOptions { Type = "float32" }));
        Assert.Equal(-1, ModbusMeterSource.Decode([0xFFFF], new RegisterOptions { Type = "int16" }));
    }

    [Fact]
    public void ModbusDecode_LovatoDmeD310Example()
    {
        // Example from the Lovato DMED manual: L2 active power reply 00 01 FB 00 = 1297.92 W (unit W/100).
        var r = new RegisterOptions { Type = "int32", Scale = 0.01 };
        Assert.Equal(1297.92, ModbusMeterSource.Decode([0x0001, 0xFB00], r) * r.Scale, 6);
        // Export on L1 is a negative signed long: -100.20 W.
        Assert.Equal(-100.2, ModbusMeterSource.Decode([0xFFFF, 0xD8DC], r) * r.Scale, 6);
    }
}
