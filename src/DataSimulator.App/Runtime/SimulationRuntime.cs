using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using DataSimulator.Core.Models;
using DataSimulator.Core.Simulation;
using DataSimulator.Network.Publishers;
using DataSimulator.Protocols.Encoders;

namespace DataSimulator.App.Runtime;

public sealed class SimulationRuntime : IAsyncDisposable
{
    private readonly ObservableCollection<DeviceSettings> _devices;
    private readonly Dictionary<StreamSettings, IOutputPublisher> _publishers = [];
    private readonly Dictionary<StreamSettings, ISonarDatagramSource> _sonarSources = [];
    private readonly Dictionary<DeviceSettings, DeviceSimulator> _simulators = [];
    private readonly Dictionary<StreamSettings, DateTime> _nextSendUtc = [];
    private readonly Dictionary<StreamSettings, DateTime> _nextZdaUtc = [];
    private readonly Action<string> _log;

    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private TimeSynchronization? _timeSynchronization;

    public SimulationRuntime(ObservableCollection<DeviceSettings> devices, Action<string> log)
    {
        _devices = devices;
        _log = log;
    }

    public async Task StartAsync()
    {
        if (_cts is not null)
        {
            return;
        }

        foreach (var device in _devices)
        {
            device.ValidateConfiguration();
        }

        LogDuplicateEndpointWarnings();

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _timeSynchronization = new TimeSynchronization(DateTime.UtcNow);
        var startedStreams = 0;
        var failedStreams = 0;

        foreach (var device in _devices)
        {
            _simulators[device] = new DeviceSimulator(device);
            foreach (var stream in device.Streams.Where(s => s.Enabled))
            {
                stream.ResetCounters();
                try
                {
                    var publisher = PublisherFactory.Create(stream);
                    await publisher.StartAsync(token);
                    _publishers[stream] = publisher;

                    if (stream.MessageType == MessageType.S7k)
                    {
                        ConfigureSonarSource(device, stream);
                    }

                    _nextSendUtc[stream] = DateTime.UtcNow;
                    if (StreamCarriesGga(stream.MessageType) && _timeSynchronization is not null)
                    {
                        _nextZdaUtc[stream] = _timeSynchronization.NextZdaUtc;
                    }

                    stream.UpdateTransportState(publisher.Status, publisher.ConnectedClients);
                    stream.LastEmissionSummary = $"Ready: {publisher.Status}";
                    startedStreams++;
                }
                catch (Exception ex)
                {
                    failedStreams++;
                    stream.UpdateTransportState($"Error: {ex.Message}", 0);
                    stream.LastEmissionSummary = $"Failed to start stream: {ex.Message}";
                    _log($"Stream start failed for '{device.Name}/{stream.Name}': {ex.Message}");
                }
            }
        }

        if (startedStreams == 0)
        {
            await StopAsync();
            throw new InvalidOperationException("No enabled streams could be started. Check Runtime Log for stream errors.");
        }

        if (failedStreams > 0)
        {
            _log($"Simulation started with {failedStreams} stream error(s). Remaining streams are running.");
        }

        _loopTask = Task.Run(async () =>
        {
            var lastTick = DateTime.UtcNow;

            while (!token.IsCancellationRequested)
            {
                var now = DateTime.UtcNow;
                var delta = now - lastTick;
                lastTick = now;
                DateTime? zdaTickUtc = null;

                if (_timeSynchronization?.ShouldEmitZda(now) == true)
                {
                    zdaTickUtc = _timeSynchronization.AdvanceZdaAnchor(now);
                }

                var synchronizedUtc = _timeSynchronization?.GetInterpolatedUtc(now) ?? now;

                foreach (var device in _devices)
                {
                    if (!_simulators.TryGetValue(device, out var simulator))
                    {
                        continue;
                    }

                    var state = simulator.Advance(delta, synchronizedUtc);
                    foreach (var stream in device.Streams.Where(s => s.Enabled))
                    {
                        if (!_publishers.TryGetValue(stream, out var publisher))
                        {
                            continue;
                        }

                        try
                        {
                            stream.UpdateTransportState(publisher.Status, publisher.ConnectedClients);

                            if (now < _nextSendUtc[stream])
                            {
                                continue;
                            }

                            if (stream.MessageType == MessageType.S7k && _sonarSources.TryGetValue(stream, out var source))
                            {
                                var s7kPayloads = source.GetNextDatagrams(synchronizedUtc, _timeSynchronization?.LastZdaUtc ?? synchronizedUtc);
                                if (s7kPayloads.Count == 0)
                                {
                                    _nextSendUtc[stream] = now.AddMilliseconds(1000.0 / Math.Max(1, stream.UpdateRateHz));
                                    continue;
                                }

                                byte[]? s7kPreviewPayload = null;
                                var s7kEmissionParts = new List<string>();
                                foreach (var s7kPayload in s7kPayloads)
                                {
                                    await publisher.PublishAsync(s7kPayload, token);
                                    stream.IncrementSentPackets();
                                    s7kPreviewPayload = s7kPreviewPayload is null ? s7kPayload : CombinePayloads(s7kPreviewPayload, s7kPayload);
                                    s7kEmissionParts.Add(GetSonarPacketLabel(s7kPayload));
                                }

                                stream.LastMessagePreview = FormatMessagePreview(s7kPreviewPayload ?? Array.Empty<byte>());
                                stream.LastEmissionSummary = FormatEmissionSummary(now, s7kEmissionParts, stream);
                                stream.UpdateTransportState(publisher.Status, publisher.ConnectedClients);
                                _nextSendUtc[stream] = now.AddMilliseconds(1000.0 / Math.Max(1, stream.UpdateRateHz));
                                continue;
                            }

                            var payload = EncodeMessage(stream, state, device, _timeSynchronization?.LastZdaUtc ?? synchronizedUtc);
                            await publisher.PublishAsync(payload, token);
                            stream.IncrementSentPackets();
                            var previewPayload = payload.ToArray();
                            var emissionParts = GetEmissionParts(stream.MessageType);

                            if (StreamCarriesGga(stream.MessageType) &&
                                zdaTickUtc is not null &&
                                _nextZdaUtc.TryGetValue(stream, out var nextZdaUtc) &&
                                zdaTickUtc.Value >= nextZdaUtc)
                            {
                                var zdaPayload = Encoding.ASCII.GetBytes(NmeaEncoder.BuildZda(zdaTickUtc.Value) + "\r\n");
                                await publisher.PublishAsync(zdaPayload, token);
                                stream.IncrementSentPackets();
                                previewPayload = CombinePayloads(previewPayload, zdaPayload);
                                emissionParts.Add("ZDA");
                                _nextZdaUtc[stream] = zdaTickUtc.Value.AddSeconds(1);
                            }

                            stream.LastMessagePreview = FormatMessagePreview(previewPayload);
                            stream.LastEmissionSummary = FormatEmissionSummary(now, emissionParts, stream);

                            stream.UpdateTransportState(publisher.Status, publisher.ConnectedClients);
                            _nextSendUtc[stream] = now.AddMilliseconds(1000.0 / Math.Max(1, stream.UpdateRateHz));
                        }
                        catch (Exception ex)
                        {
                            await HandleStreamFailureAsync(stream, publisher, ex, token);
                        }
                    }
                }

                await Task.Delay(5, token);
            }
        }, token);

        _log("Simulation started.");
    }

    public async Task StopAsync()
    {
        if (_cts is null)
        {
            return;
        }

        _cts.Cancel();
        if (_loopTask is not null)
        {
            try
            {
                await _loopTask;
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown path.
            }
        }

        foreach (var publisher in _publishers.Values)
        {
            await publisher.DisposeAsync();
        }

        foreach (var source in _sonarSources.Values)
        {
            source.Dispose();
        }

        foreach (var device in _devices)
        {
            foreach (var stream in device.Streams)
            {
                stream.UpdateTransportState("Stopped", 0);
            }
        }

        _publishers.Clear();
        _sonarSources.Clear();
        _simulators.Clear();
        _nextSendUtc.Clear();
        _nextZdaUtc.Clear();

        _cts.Dispose();
        _cts = null;
        _loopTask = null;
        _timeSynchronization = null;

        _log("Simulation stopped.");
    }

    private byte[] EncodeMessage(StreamSettings stream, SimulatorState state, DeviceSettings device, DateTime lastZdaUtc)
    {
        var messageType = stream.MessageType;

        return messageType switch
        {
            MessageType.GgaHdt => BuildNmeaPayload(NmeaEncoder.BuildGga(state), NmeaEncoder.BuildHdt(state)),
            MessageType.Gga => Encoding.ASCII.GetBytes(NmeaEncoder.BuildGga(state) + "\r\n"),
            MessageType.Hdt => Encoding.ASCII.GetBytes(NmeaEncoder.BuildHdt(state) + "\r\n"),
            MessageType.Tss1 => Encoding.ASCII.GetBytes(Tss1Encoder.Build(state, device.Tss1Status)),
            MessageType.S7k => S7kPlaceholderEncoder.Build(state, lastZdaUtc, device.Sonar.Soundings, device.Sonar.SwathAngleDeg, device.Sonar.NadirDepthM),
            _ => Array.Empty<byte>(),
        };
    }

    private static byte[] BuildNmeaPayload(params string[] sentences)
    {
        var builder = new StringBuilder();
        foreach (var sentence in sentences.Where(sentence => !string.IsNullOrWhiteSpace(sentence)))
        {
            builder.Append(sentence).Append("\r\n");
        }

        return Encoding.ASCII.GetBytes(builder.ToString());
    }

    private static bool StreamCarriesGga(MessageType messageType)
    {
        return messageType is MessageType.Gga or MessageType.GgaHdt;
    }

    private static byte[] CombinePayloads(ReadOnlyMemory<byte> firstPayload, ReadOnlyMemory<byte> secondPayload)
    {
        var combined = new byte[firstPayload.Length + secondPayload.Length];
        firstPayload.CopyTo(combined);
        secondPayload.CopyTo(combined.AsMemory(firstPayload.Length));
        return combined;
    }

    private static List<string> GetEmissionParts(MessageType messageType)
    {
        return messageType switch
        {
            MessageType.GgaHdt => ["GGA", "HDT"],
            MessageType.Gga => ["GGA"],
            MessageType.Hdt => ["HDT"],
            MessageType.Tss1 => ["TSS1"],
            MessageType.S7k => ["S7K"],
            _ => [messageType.ToString().ToUpperInvariant()]
        };
    }

    private static string FormatEmissionSummary(DateTime utcNow, IReadOnlyCollection<string> emissionParts, StreamSettings stream)
    {
        var scope = emissionParts.Count > 1 ? "Grouped" : "Single";
        return $"{scope} emission at {utcNow:HH:mm:ss.fff} UTC: {string.Join(" + ", emissionParts)} via {stream.TransportStatus}";
    }

    private static string FormatMessagePreview(byte[] payload)
    {
        if (payload.Length == 0)
            return "(empty payload)";

        if (LooksBinary(payload))
        {
            var previewLength = Math.Min(payload.Length, 64);
            var recordType = TryGetS7kRecordType(payload);
            return $"binary payload ({payload.Length} bytes)\nrecord type: {recordType}\nhex[0..{previewLength - 1}]: {BitConverter.ToString(payload, 0, previewLength)}";
        }

        try
        {
            var text = Encoding.ASCII.GetString(payload);
            var lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            var preview = string.Join("\n", lines.Take(10).Select(l => l.Length > 150 ? l.Substring(0, 150) + "..." : l));
            return preview;
        }
        catch
        {
            return $"({payload.Length} bytes - binary data)";
        }
    }

    private static bool LooksBinary(byte[] payload)
    {
        var sampleLength = Math.Min(payload.Length, 64);
        var nonPrintable = 0;
        for (var i = 0; i < sampleLength; i++)
        {
            var value = payload[i];
            if (value == 9 || value == 10 || value == 13)
            {
                continue;
            }

            if (value < 32 || value > 126)
            {
                nonPrintable++;
            }
        }

        return nonPrintable > sampleLength / 4;
    }

    private static uint TryGetS7kRecordType(byte[] payload)
    {
        return payload.Length >= 36 ? BitConverter.ToUInt32(payload, 32) : 0;
    }

    private static string GetSonarPacketLabel(byte[] payload)
    {
        if (payload.Length >= 8 && payload[0] == 0x24)
        {
            if (payload[1] == (byte)'G' && payload[2] == (byte)'R' && payload[3] == (byte)'P')
            {
                var groupId = BitConverter.ToUInt16(payload, 4);
                return $"GRP:{groupId}";
            }

            if (payload[1] == (byte)'M' && payload[2] == (byte)'S' && payload[3] == (byte)'G')
            {
                var messageId = BitConverter.ToUInt16(payload, 4);
                return $"MSG:{messageId}";
            }
        }

        return $"S7K:{TryGetS7kRecordType(payload)}";
    }

    private void ConfigureSonarSource(DeviceSettings device, StreamSettings stream)
    {
        if (_sonarSources.ContainsKey(stream))
        {
            return;
        }

        if (TryCreateSonarSource(device.Sonar.OutputMode, out var source, out var error) && source is not null)
        {
            _sonarSources[stream] = source;
            stream.LastEmissionSummary = $"S7K source ready: {source.Description}";
            _log(stream.LastEmissionSummary);
            return;
        }

        stream.LastEmissionSummary = $"S7K source not initialized; using synthetic placeholder. {error}";
        _log(stream.LastEmissionSummary);
    }

    private bool TryCreateSonarSource(SonarOutputMode mode, out ISonarDatagramSource? source, out string? error)
    {
        source = null;
        error = null;

        switch (mode)
        {
            case SonarOutputMode.PcapNetworkReplay:
                return TryCreatePcapSource(out source, out error);
            case SonarOutputMode.RawS7kReplay:
                return TryCreateRawS7kSource(out source, out error);
            case SonarOutputMode.SyntheticPlaceholder:
                error = "Synthetic placeholder mode selected.";
                return false;
            case SonarOutputMode.Auto:
            default:
                if (TryCreatePcapSource(out source, out error))
                {
                    return true;
                }

                if (TryCreateRawS7kSource(out source, out error))
                {
                    return true;
                }

                error = "No compatible .pcapng or .s7k capture was found.";
                return false;
        }
    }

    private bool TryCreatePcapSource(out ISonarDatagramSource? source, out string? error)
    {
        source = null;
        error = null;
        var pcapPath = TryResolveCapturePath("*.pcapng");
        if (pcapPath is null)
        {
            error = "PCAP capture file was not found.";
            return false;
        }

        if (!NorbitPcapReplayer.TryCreate(pcapPath, out var replayer, out error) || replayer is null)
        {
            return false;
        }

        source = replayer;
        return true;
    }

    private bool TryCreateRawS7kSource(out ISonarDatagramSource? source, out string? error)
    {
        source = null;
        error = null;
        var s7kPath = TryResolveCapturePath("*.s7k");
        if (s7kPath is null)
        {
            error = "S7K capture file was not found.";
            return false;
        }

        if (!S7kCaptureReplayer.TryCreate(s7kPath, out var replayer, out error) || replayer is null)
        {
            return false;
        }

        source = replayer;
        return true;
    }

    private static string? TryResolveCapturePath(string pattern)
    {
        var envPath = Environment.GetEnvironmentVariable("DATASIM_SONAR_FILE");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
        {
            return envPath;
        }

        var modeSpecificEnv = pattern.Equals("*.pcapng", StringComparison.OrdinalIgnoreCase)
            ? Environment.GetEnvironmentVariable("DATASIM_PCAP_FILE")
            : Environment.GetEnvironmentVariable("DATASIM_S7K_FILE");

        if (!string.IsNullOrWhiteSpace(modeSpecificEnv) && File.Exists(modeSpecificEnv))
        {
            return modeSpecificEnv;
        }

        var currentDirectory = Directory.GetCurrentDirectory();
        var fromCurrentDocs = Directory.Exists(Path.Combine(currentDirectory, "docs"))
            ? Directory.GetFiles(Path.Combine(currentDirectory, "docs"), pattern, SearchOption.TopDirectoryOnly).FirstOrDefault()
            : null;
        if (!string.IsNullOrWhiteSpace(fromCurrentDocs))
        {
            return fromCurrentDocs;
        }

        var fromCurrentRoot = Directory.GetFiles(currentDirectory, pattern, SearchOption.TopDirectoryOnly).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(fromCurrentRoot))
        {
            return fromCurrentRoot;
        }

        var probe = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 8 && probe is not null; depth++)
        {
            var docsPath = Path.Combine(probe.FullName, "docs");
            if (Directory.Exists(docsPath))
            {
                var file = Directory.GetFiles(docsPath, pattern, SearchOption.TopDirectoryOnly).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(file))
                {
                    return file;
                }
            }

            probe = probe.Parent;
        }

        return null;
    }

    private async Task HandleStreamFailureAsync(StreamSettings stream, IOutputPublisher publisher, Exception exception, CancellationToken cancellationToken)
    {
        var message = exception is OperationCanceledException && cancellationToken.IsCancellationRequested
            ? "Stream stopped."
            : exception.Message;

        stream.UpdateTransportState($"Error: {message}", 0);
        stream.LastEmissionSummary = $"Stream faulted: {message}";
        _log($"Stream faulted '{stream.Name}': {message}");

        _publishers.Remove(stream);
        _nextSendUtc.Remove(stream);
        _nextZdaUtc.Remove(stream);

        try
        {
            await publisher.DisposeAsync();
        }
        catch
        {
            // Ignore dispose errors after a stream fault.
        }
    }

    private void LogDuplicateEndpointWarnings()
    {
        var duplicates = _devices
            .SelectMany(device => device.Streams.Where(stream => stream.Enabled).Select(stream => new
            {
                DeviceName = device.Name,
                Stream = stream,
                Key = BuildEndpointKey(stream)
            }))
            .Where(entry => entry.Key is not null)
            .GroupBy(entry => entry.Key!)
            .Where(group => group.Count() > 1)
            .ToList();

        foreach (var duplicate in duplicates)
        {
            var members = string.Join(", ", duplicate.Select(entry => $"{entry.DeviceName}/{entry.Stream.Name}"));
            _log($"Warning: multiple enabled streams share endpoint {duplicate.Key}: {members}. Receivers on that endpoint will see mixed data.");
        }
    }

    private static string? BuildEndpointKey(StreamSettings stream)
    {
        return stream.TransportType switch
        {
            TransportType.Udp => $"UDP {stream.Host}:{stream.Port}",
            TransportType.TcpServer => $"TCP {stream.Host}:{stream.Port}",
            TransportType.MulticastUdp => $"MCAST {stream.MulticastGroup}:{stream.Port}",
            TransportType.Serial => string.IsNullOrWhiteSpace(stream.SerialPortName) ? null : $"SERIAL {stream.SerialPortName}@{stream.BaudRate}",
            _ => null,
        };
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }
}
