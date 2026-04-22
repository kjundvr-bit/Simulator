using DataSimulator.Core.Models;

namespace DataSimulator.Network.Publishers;

public static class PublisherFactory
{
    public static IOutputPublisher Create(StreamSettings streamSettings)
    {
        return streamSettings.TransportType switch
        {
            TransportType.Udp => new UdpPublisher(streamSettings.Host, streamSettings.Port),
            TransportType.TcpServer => new TcpServerPublisher(streamSettings.Host, streamSettings.Port),
            TransportType.MulticastUdp => new MulticastUdpPublisher(streamSettings.MulticastGroup, streamSettings.Port),
            TransportType.Serial => new SerialPublisher(streamSettings.SerialPortName, streamSettings.BaudRate),
            _ => throw new InvalidOperationException($"Unsupported transport type: {streamSettings.TransportType}"),
        };
    }
}
