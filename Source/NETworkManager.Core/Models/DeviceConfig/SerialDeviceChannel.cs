using System.IO.Ports;

namespace NETworkManager.Models.DeviceConfig;

/// <summary>
///     Connection over a console cable (8 data bits, no parity, 1 stop bit).
/// </summary>
public sealed class SerialDeviceChannel : IDeviceChannel
{
    private readonly SerialPort _port;

    public SerialDeviceChannel(string portName, int baudRate)
    {
        _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            DtrEnable = true,
            RtsEnable = true,
            WriteTimeout = 5000
        };

        _port.Open();

        // Wakes up the console
        _port.Write("\r");
    }

    public static string[] GetPortNames()
    {
        return SerialPort.GetPortNames();
    }

    public void Write(string text)
    {
        _port.Write(text);
    }

    public string Read()
    {
        return _port.ReadExisting();
    }

    public void Dispose()
    {
        _port.Dispose();
    }
}
