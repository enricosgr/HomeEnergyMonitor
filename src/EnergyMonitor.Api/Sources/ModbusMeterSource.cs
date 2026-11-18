using System.IO.Ports;
using System.Net.Sockets;
using NModbus;
using NModbus.Serial;

namespace EnergyMonitor.Api.Sources;

/// <summary>Reads active power from a Modbus RTU/TCP energy meter (e.g. the DME310 already in the panel).</summary>
public sealed class ModbusMeterSource(ModbusOptions o, ILogger<ModbusMeterSource> log) : IMeterSource, IDisposable
{
    private IModbusMaster? _master;
    private IDisposable? _transport;

    public string Name => $"modbus-{o.Mode}";

    public async Task<MeterReading> ReadAsync(CancellationToken ct)
    {
        try
        {
            var master = _master ??= Connect();
            var grid = await ReadRegister(master, o.GridPower);
            var pv = o.PvPower is null ? 0 : await ReadRegister(master, o.PvPower);
            return new MeterReading(DateTime.UtcNow, grid, Math.Max(0, pv));
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Modbus read failed, reconnecting");
            Dispose();
            throw;
        }
    }

    private IModbusMaster Connect()
    {
        var factory = new ModbusFactory();
        if (o.Mode.Equals("tcp", StringComparison.OrdinalIgnoreCase))
        {
            var client = new TcpClient(o.Host, o.Port);
            _transport = client;
            return factory.CreateMaster(client);
        }
        var port = new SerialPort(o.SerialPort, o.BaudRate, Parity.None, 8, StopBits.One) { ReadTimeout = 1000, WriteTimeout = 1000 };
        port.Open();
        _transport = port;
        return factory.CreateRtuMaster(new SerialPortAdapter(port));
    }

    private async Task<double> ReadRegister(IModbusMaster m, RegisterOptions r)
    {
        ushort count = r.Type == "int16" ? (ushort)1 : (ushort)2;
        var regs = r.Function == "holding"
            ? await m.ReadHoldingRegistersAsync(o.SlaveId, r.Address, count)
            : await m.ReadInputRegistersAsync(o.SlaveId, r.Address, count);
        return Decode(regs, r) * r.Scale * r.Sign;
    }

    public static double Decode(ushort[] regs, RegisterOptions r)
    {
        if (r.Type == "int16") return (short)regs[0];
        var (hi, lo) = r.WordSwap ? (regs[1], regs[0]) : (regs[0], regs[1]);
        var raw = ((uint)hi << 16) | lo;
        return r.Type == "float32" ? BitConverter.Int32BitsToSingle((int)raw) : (int)raw;
    }

    public void Dispose()
    {
        _master?.Dispose();
        _transport?.Dispose();
        _master = null;
        _transport = null;
    }
}
