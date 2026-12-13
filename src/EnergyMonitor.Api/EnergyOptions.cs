namespace EnergyMonitor.Api;

public class EnergyOptions
{
    public const string Section = "Energy";

    /// <summary>simulator | modbus | shelly</summary>
    public string Source { get; set; } = "simulator";
    public string TimeZone { get; set; } = "Europe/Rome";
    public double PlantKwp { get; set; } = 3.0;
    /// <summary>Contractual power limit in W (used for gauge scales).</summary>
    public double ContractW { get; set; } = 4500;
    public double PriceImportEurKwh { get; set; } = 0.25;
    public double PriceExportEurKwh { get; set; } = 0.10;
    public int MinuteRetentionDays { get; set; } = 90;
    public int PollIntervalMs { get; set; } = 1000;
    public int SimulatorBackfillDays { get; set; } = 400;
    public ModbusOptions Modbus { get; set; } = new();
    public ShellyOptions Shelly { get; set; } = new();
}

public class ModbusOptions
{
    /// <summary>
    /// "rtu" (USB-RS485 adapter), "tcp" (Modbus TCP gateway) or "rtuovertcp"
    /// (Modbus RTU frames over a raw TCP socket, e.g. Lovato EXM10 13 with the meter protocol set to RTU).
    /// </summary>
    public string Mode { get; set; } = "rtu";
    public string SerialPort { get; set; } = "/dev/ttyUSB0";
    public int BaudRate { get; set; } = 9600;
    public string Host { get; set; } = "192.168.1.50";
    public int Port { get; set; } = 502;
    public byte SlaveId { get; set; } = 1;
    /// <summary>Connect/read/write timeout in milliseconds.</summary>
    public int TimeoutMs { get; set; } = 2000;
    /// <summary>Register map — check the meter manual (DME310 / other).</summary>
    public RegisterOptions GridPower { get; set; } = new();
    public RegisterOptions? PvPower { get; set; }
}

public class RegisterOptions
{
    public ushort Address { get; set; }
    /// <summary>"input" (FC04) or "holding" (FC03)</summary>
    public string Function { get; set; } = "input";
    /// <summary>float32 | int32 | int16</summary>
    public string Type { get; set; } = "int32";
    public bool WordSwap { get; set; }
    /// <summary>Multiplier applied to the raw value to get W.</summary>
    public double Scale { get; set; } = 1;
    /// <summary>-1 if the meter reports import as negative.</summary>
    public double Sign { get; set; } = 1;
}

public class ShellyOptions
{
    public string BaseUrl { get; set; } = "http://192.168.1.60";
    /// <summary>EM1 channel ids on a Shelly Pro EM (Gen2 RPC API).</summary>
    public int GridChannel { get; set; } = 0;
    public int? PvChannel { get; set; } = 1;
    public double GridSign { get; set; } = 1;
}
