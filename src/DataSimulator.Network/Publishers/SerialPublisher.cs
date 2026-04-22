using System.IO.Ports;

namespace DataSimulator.Network.Publishers;

public sealed class SerialPublisher : IOutputPublisher
{
    private readonly string _portName;
    private readonly int _baudRate;
    private readonly SerialPort _serialPort;

    public SerialPublisher(string portName, int baudRate)
    {
        _portName = portName;
        _baudRate = baudRate;
        _serialPort = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            Handshake = Handshake.None,
            DtrEnable = false,
            RtsEnable = false,
            WriteTimeout = 1000
        };
    }

    public int ConnectedClients => 0;

    public string Status => $"Ready Serial {_portName} @{_baudRate} 8N1";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_serialPort.IsOpen)
        {
            try
            {
                _serialPort.Open();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Unable to open serial port {_portName}. Verify the port exists, is not in use, and matches your virtual COM pair. {ex.Message}",
                    ex);
            }
        }

        return Task.CompletedTask;
    }

    public Task PublishAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        return _serialPort.BaseStream.WriteAsync(payload, cancellationToken).AsTask();
    }

    public ValueTask DisposeAsync()
    {
        if (_serialPort.IsOpen)
        {
            _serialPort.Close();
        }

        _serialPort.Dispose();
        return ValueTask.CompletedTask;
    }
}