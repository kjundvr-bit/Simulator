using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace DataSimulator.Network.Publishers;

public sealed class TcpServerPublisher(string bindHost, int port) : IOutputPublisher
{
    private readonly TcpListener _listener = new(IPAddress.Parse(bindHost), port);
    private readonly ConcurrentDictionary<TcpClient, byte> _clients = new();
    private Task? _acceptLoop;

    public int ConnectedClients => _clients.Count;

    public string Status => $"Listening TCP {bindHost}:{port}";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _listener.Start();
        _acceptLoop = Task.Run(async () =>
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(cancellationToken);
                    _clients.TryAdd(client, 0);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(100, cancellationToken);
                }
            }
        }, cancellationToken);

        return Task.CompletedTask;
    }

    public async Task PublishAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        foreach (var entry in _clients.Keys)
        {
            if (!entry.Connected)
            {
                RemoveClient(entry);
                continue;
            }

            try
            {
                await entry.GetStream().WriteAsync(payload, cancellationToken);
                await entry.GetStream().FlushAsync(cancellationToken);
            }
            catch
            {
                RemoveClient(entry);
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        _listener.Stop();
        foreach (var client in _clients.Keys)
        {
            RemoveClient(client);
        }

        return ValueTask.CompletedTask;
    }

    private void RemoveClient(TcpClient client)
    {
        if (_clients.TryRemove(client, out _))
        {
            client.Dispose();
        }
    }
}
