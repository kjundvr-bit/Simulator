namespace DataSimulator.Network.Publishers;

public interface IOutputPublisher : IAsyncDisposable
{
    int ConnectedClients { get; }
    string Status { get; }

    Task StartAsync(CancellationToken cancellationToken);
    Task PublishAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken);
}
