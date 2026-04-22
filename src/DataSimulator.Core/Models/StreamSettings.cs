using System.ComponentModel;
using System.Net;
using System.Runtime.CompilerServices;

namespace DataSimulator.Core.Models;

public sealed class StreamSettings : INotifyPropertyChanged
{
    private int _connectedClients;
    private int _baudRate = 38400;
    private bool _enabled = true;
    private string _host = "127.0.0.1";
    private string _lastEmissionSummary = string.Empty;
    private string _lastMessagePreview = string.Empty;
    private MessageType _messageType;
    private string _multicastGroup = "239.1.1.1";
    private string _name = "Stream";
    private int _port = 5000;
    private string _serialPortName = "COM5";
    private long _sentPackets;
    private string _transportStatus = "Stopped";
    private TransportType _transportType = TransportType.Udp;
    private int _updateRateHz = 50;

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            _name = value;
            OnPropertyChanged();
        }
    }

    public MessageType MessageType
    {
        get => _messageType;
        set
        {
            if (_messageType == value)
            {
                return;
            }

            _messageType = value;
            OnPropertyChanged();
        }
    }

    public TransportType TransportType
    {
        get => _transportType;
        set
        {
            if (_transportType == value)
            {
                return;
            }

            _transportType = value;
            OnPropertyChanged();
        }
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            OnPropertyChanged();
        }
    }

    public string Host
    {
        get => _host;
        set
        {
            if (_host == value)
            {
                return;
            }

            _host = value;
            OnPropertyChanged();
        }
    }

    public string MulticastGroup
    {
        get => _multicastGroup;
        set
        {
            if (_multicastGroup == value)
            {
                return;
            }

            _multicastGroup = value;
            OnPropertyChanged();
        }
    }

    public int Port
    {
        get => _port;
        set
        {
            if (_port == value)
            {
                return;
            }

            _port = value;
            OnPropertyChanged();
        }
    }

    public string SerialPortName
    {
        get => _serialPortName;
        set
        {
            if (_serialPortName == value)
            {
                return;
            }

            _serialPortName = value;
            OnPropertyChanged();
        }
    }

    public int BaudRate
    {
        get => _baudRate;
        set
        {
            if (_baudRate == value)
            {
                return;
            }

            _baudRate = value;
            OnPropertyChanged();
        }
    }

    public int UpdateRateHz
    {
        get => _updateRateHz;
        set
        {
            if (_updateRateHz == value)
            {
                return;
            }

            _updateRateHz = value;
            OnPropertyChanged();
        }
    }

    public long SentPackets
    {
        get => _sentPackets;
        private set
        {
            if (_sentPackets == value)
            {
                return;
            }

            _sentPackets = value;
            OnPropertyChanged();
        }
    }

    public int ConnectedClients
    {
        get => _connectedClients;
        private set
        {
            if (_connectedClients == value)
            {
                return;
            }

            _connectedClients = value;
            OnPropertyChanged();
        }
    }

    public string TransportStatus
    {
        get => _transportStatus;
        private set
        {
            if (_transportStatus == value)
            {
                return;
            }

            _transportStatus = value;
            OnPropertyChanged();
        }
    }

    public string LastMessagePreview
    {
        get => _lastMessagePreview;
        set
        {
            if (_lastMessagePreview == value)
            {
                return;
            }

            _lastMessagePreview = value;
            OnPropertyChanged();
        }
    }

    public string LastEmissionSummary
    {
        get => _lastEmissionSummary;
        set
        {
            if (_lastEmissionSummary == value)
            {
                return;
            }

            _lastEmissionSummary = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void IncrementSentPackets()
    {
        SentPackets++;
    }

    public void ResetCounters()
    {
        SentPackets = 0;
        ConnectedClients = 0;
        TransportStatus = "Stopped";
        LastMessagePreview = string.Empty;
        LastEmissionSummary = string.Empty;
    }

    public void UpdateTransportState(string transportStatus, int connectedClients)
    {
        TransportStatus = transportStatus;
        ConnectedClients = connectedClients;
    }

    public void ValidateConfiguration()
    {
        if (UpdateRateHz <= 0)
        {
            throw new InvalidOperationException($"{Name}: update rate must be greater than 0 Hz.");
        }

        if (TransportType != TransportType.Serial && (Port < 1 || Port > 65535))
        {
            throw new InvalidOperationException($"{Name}: port must be between 1 and 65535.");
        }

        switch (TransportType)
        {
            case TransportType.Udp:
            case TransportType.TcpServer:
                if (!IPAddress.TryParse(Host, out _))
                {
                    throw new InvalidOperationException($"{Name}: host must be a valid IP address.");
                }
                break;
            case TransportType.MulticastUdp:
                if (!IPAddress.TryParse(MulticastGroup, out var multicastAddress) || !IsMulticast(multicastAddress))
                {
                    throw new InvalidOperationException($"{Name}: multicast group must be a valid multicast IP address.");
                }
                break;
            case TransportType.Serial:
                if (string.IsNullOrWhiteSpace(SerialPortName))
                {
                    throw new InvalidOperationException($"{Name}: COM port name is required for serial transport.");
                }

                if (BaudRate < 300 || BaudRate > 921600)
                {
                    throw new InvalidOperationException($"{Name}: baud rate must be between 300 and 921600.");
                }
                break;
        }
    }

    private static bool IsMulticast(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 && bytes[0] >= 224 && bytes[0] <= 239;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
