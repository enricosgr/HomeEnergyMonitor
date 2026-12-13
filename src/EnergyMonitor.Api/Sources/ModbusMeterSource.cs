using System.IO.Ports;
using System.Net.Sockets;
using NModbus;
using NModbus.IO;
using NModbus.Serial;

namespace EnergyMonitor.Api.Sources;

/// <summary>
/// Reads active power from a Modbus energy meter (e.g. the Lovato DME D310 already in the panel).
/// Modes: "rtu" (USB-RS485 adapter), "tcp" (Modbus TCP) or "rtuovertcp" (Modbus RTU frames over a raw
/// TCP socket, as many Ethernet interfaces such as the Lovato EXM10 13 do when the meter protocol is RTU).
/// </summary>
public sealed class ModbusMeterSource(ModbusOptions o, ILogger<ModbusMeterSource> log) : IMeterSource, IDisposable
{
    private IModbusMaster? _master;
    private IDisposable? _transport;

    public string Name => $"modbus-{o.Mode}";

    public async Task<MeterReading> ReadAsync(CancellationToken ct)
    {
        try
        {
            var master = _master ??= await ConnectAsync(ct);
            var grid = await ReadRegister(master, o.GridPower);
            var pv = o.PvPower is null ? 0 : await ReadRegister(master, o.PvPower);
            return new MeterReading(DateTime.UtcNow, grid, Math.Max(0, pv));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Modbus read failed, reconnecting");
            Dispose();
            throw;
        }
    }

    private async Task<IModbusMaster> ConnectAsync(CancellationToken ct)
    {
        var factory = new ModbusFactory();
        var mode = o.Mode.ToLowerInvariant();
        if (mode is "tcp" or "rtuovertcp")
        {
            var client = new TcpClient { ReceiveTimeout = o.TimeoutMs, SendTimeout = o.TimeoutMs };
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(o.TimeoutMs);
                await client.ConnectAsync(o.Host, o.Port, cts.Token);
            }
            catch
            {
                client.Dispose();
                throw;
            }
            _transport = client;
            if (mode == "tcp") return factory.CreateMaster(client);
            return factory.CreateRtuMaster(new TcpStreamResource(client));
        }
        var port = new SerialPort(o.SerialPort, o.BaudRate, Parity.None, 8, StopBits.One) { ReadTimeout = o.TimeoutMs, WriteTimeout = o.TimeoutMs };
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

    /// <summary>Raw TCP socket exposed as a stream for Modbus RTU framing.</summary>
    private sealed class TcpStreamResource(TcpClient client) : IStreamResource
    {
        private readonly NetworkStream _stream = client.GetStream();

        public int InfiniteTimeout => Timeout.Infinite;
        public int ReadTimeout { get => _stream.ReadTimeout; set => _stream.ReadTimeout = value; }
        public int WriteTimeout { get => _stream.WriteTimeout; set => _stream.WriteTimeout = value; }

        public void DiscardInBuffer()
        {
            var buf = new byte[256];
            while (client.Available > 0 && _stream.Read(buf, 0, Math.Min(buf.Length, client.Available)) > 0) { }
        }

        public int Read(byte[] buffer, int offset, int count) => _stream.Read(buffer, offset, count);
        public void Write(byte[] buffer, int offset, int count) => _stream.Write(buffer, offset, count);
        public void Dispose() { /* the TcpClient is owned and disposed by ModbusMeterSource */ }
    }
}
