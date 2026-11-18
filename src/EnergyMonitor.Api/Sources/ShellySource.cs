using System.Text.Json;

namespace EnergyMonitor.Api.Sources;

/// <summary>Shelly Pro EM (Gen2) via local RPC: GET /rpc/EM1.GetStatus?id=N → act_power.</summary>
public class ShellySource(HttpClient http, ShellyOptions o) : IMeterSource
{
    public string Name => "shelly";

    public async Task<MeterReading> ReadAsync(CancellationToken ct)
    {
        var grid = await Power(o.GridChannel, ct) * o.GridSign;
        var pv = o.PvChannel is int ch ? Math.Abs(await Power(ch, ct)) : 0;
        return new MeterReading(DateTime.UtcNow, grid, pv);
    }

    private async Task<double> Power(int channel, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"{o.BaseUrl.TrimEnd('/')}/rpc/EM1.GetStatus?id={channel}", ct));
        return doc.RootElement.GetProperty("act_power").GetDouble();
    }
}
