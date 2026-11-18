using EnergyMonitor.Api.Data;
using EnergyMonitor.Api.Sources;

namespace EnergyMonitor.Api.Services;

public record LiveSnapshot(
    DateTime TimestampUtc, double GridW, double PvW, double LoadW, string Band, bool Online, string Source,
    double TodayImportWh, double TodayExportWh, double TodayPvWh, double TodayLoadWh, double TodaySelfConsumedWh);

/// <summary>Thread-safe holder of the latest reading and today's totals.</summary>
public class LiveState
{
    private readonly Lock _lock = new();
    private LiveSnapshot? _snapshot;

    public LiveSnapshot? Snapshot { get { lock (_lock) return _snapshot; } }

    public LiveSnapshot Update(MeterReading r, EnergyBucket today, string band, string source)
    {
        var s = new LiveSnapshot(r.TimestampUtc, r.GridW, r.PvW, r.LoadW, band, true, source,
            today.ImportWh, today.ExportWh, today.PvWh, today.LoadWh, today.SelfConsumedWh);
        lock (_lock) _snapshot = s;
        return s;
    }

    public void MarkOffline()
    {
        lock (_lock) if (_snapshot is not null) _snapshot = _snapshot with { Online = false };
    }
}
