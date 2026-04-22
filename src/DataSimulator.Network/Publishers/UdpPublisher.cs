using System.Net;
using System.Net.Sockets;

namespace DataSimulator.Network.Publishers;

public sealed class UdpPublisher(string host, int port) : IOutputPublisher
{
    private readonly UdpClient _udpClient = new();
    private readonly IPEndPoint _endpoint = new(IPAddress.Parse(host), port);

    public int ConnectedClients => 0;

    public string Status => $"Ready UDP {host}:{port}";

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task PublishAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        return _udpClient.SendAsync(payload.ToArray(), _endpoint, cancellationToken).AsTask();
    }

    public ValueTask DisposeAsync()
    {
        _udpClient.Dispose();
        return ValueTask.CompletedTask;
    }
}
