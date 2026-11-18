namespace EnergyMonitor.Api.Sources;

/// <summary>One instantaneous measurement. GridW &gt; 0 = import, &lt; 0 = export.</summary>
public record MeterReading(DateTime TimestampUtc, double GridW, double PvW)
{
    public double LoadW => Math.Max(0, GridW + PvW);
}

/// <summary>A data source (simulator, Modbus meter, Shelly, ...). Called about once per second.</summary>
public interface IMeterSource
{
    string Name { get; }
    Task<MeterReading> ReadAsync(CancellationToken ct);
}
