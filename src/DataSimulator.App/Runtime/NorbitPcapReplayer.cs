using System.IO;

namespace DataSimulator.App.Runtime;

public sealed class NorbitPcapReplayer : ISonarDatagramSource
{
    private readonly IReadOnlyList<IReadOnlyList<byte[]>> _groups;
    private readonly object _syncRoot = new();
    private int _nextGroupIndex;

    private NorbitPcapReplayer(string sourcePath, string flowDescription, IReadOnlyList<IReadOnlyList<byte[]>> groups)
    {
        SourcePath = sourcePath;
        FlowDescription = flowDescription;
        _groups = groups;
    }

    public string SourcePath { get; }

    public string FlowDescription { get; }

    public string Description => $"pcap replay ({Path.GetFileName(SourcePath)} {FlowDescription})";

    public static bool TryCreate(string sourcePath, out NorbitPcapReplayer? replayer, out string? error)
    {
        replayer = null;
        error = null;

        if (!File.Exists(sourcePath))
        {
            error = $"PCAP file was not found: {sourcePath}";
            return false;
        }

        try
        {
            var bytes = File.ReadAllBytes(sourcePath);
            var packets = ParseUdpPayloadPackets(bytes)
                .Where(packet => packet.Payload.Length > 0 && packet.Payload[0] == 0x24)
                .ToList();

            if (packets.Count == 0)
            {
                error = $"No UDP payload packets with '$' message headers were found in {sourcePath}.";
                return false;
            }

            var selectedFlow = packets
                .GroupBy(packet => (packet.SourcePort, packet.DestinationPort))
                .OrderByDescending(group => group.Count())
                .First();

            var flowPackets = selectedFlow
                .OrderBy(packet => packet.TimestampTicks)
                .ThenBy(packet => packet.Ordinal)
                .ToList();

            var groups = GroupPacketsByTimestamp(flowPackets);
            if (groups.Count == 0)
            {
                error = $"No replayable packet groups were found in flow {selectedFlow.Key.SourcePort}->{selectedFlow.Key.DestinationPort}.";
                return false;
            }

            var flowDescription = $"flow {selectedFlow.Key.SourcePort}->{selectedFlow.Key.DestinationPort}, groups={groups.Count}, packets={flowPackets.Count}";
            replayer = new NorbitPcapReplayer(sourcePath, flowDescription, groups);
            return true;
        }
        catch (Exception ex)
        {
            error = $"Failed to initialize PCAP replay: {ex.Message}";
            return false;
        }
    }

    public IReadOnlyList<byte[]> GetNextDatagrams(DateTime simulatedUtc, DateTime lastZdaUtc)
    {
        lock (_syncRoot)
        {
            if (_groups.Count == 0)
            {
                return [];
            }

            var group = _groups[_nextGroupIndex];
            _nextGroupIndex = (_nextGroupIndex + 1) % _groups.Count;
            return group.Select(payload => RewriteTimeTag(payload, simulatedUtc)).ToArray();
        }
    }

    public void Dispose()
    {
        // No unmanaged resources; payloads are loaded in memory.
    }

    private static List<PcapUdpPayloadPacket> ParseUdpPayloadPackets(byte[] bytes)
    {
        var packets = new List<PcapUdpPayloadPacket>(8192);
        var offset = 0;
        var ordinal = 0;

        while (offset <= bytes.Length - 12)
        {
            var blockType = BitConverter.ToUInt32(bytes, offset);
            var blockLength = BitConverter.ToInt32(bytes, offset + 4);
            if (blockLength < 12 || offset + blockLength > bytes.Length)
            {
                break;
            }

            if (blockType == 0x00000006 && blockLength >= 32)
            {
                var timestampTicks = ((ulong)BitConverter.ToUInt32(bytes, offset + 12) << 32) | BitConverter.ToUInt32(bytes, offset + 16);
                var capturedLength = BitConverter.ToInt32(bytes, offset + 20);
                var packetOffset = offset + 28;
                if (capturedLength > 0 && packetOffset + capturedLength <= bytes.Length)
                {
                    TryParseLoopbackIpv4UdpPacket(bytes, packetOffset, capturedLength, timestampTicks, ordinal, packets);
                    ordinal++;
                }
            }

            offset += blockLength;
        }

        return packets;
    }

    private static void TryParseLoopbackIpv4UdpPacket(byte[] bytes, int packetOffset, int packetLength, ulong timestampTicks, int ordinal, ICollection<PcapUdpPayloadPacket> packets)
    {
        if (packetLength < 32)
        {
            return;
        }

        var family = BitConverter.ToUInt32(bytes, packetOffset);
        if (family != 2)
        {
            return;
        }

        var ipOffset = packetOffset + 4;
        var version = (bytes[ipOffset] >> 4) & 0x0F;
        if (version != 4)
        {
            return;
        }

        var ihlBytes = (bytes[ipOffset] & 0x0F) * 4;
        if (ihlBytes < 20 || packetLength < 4 + ihlBytes + 8)
        {
            return;
        }

        var protocol = bytes[ipOffset + 9];
        if (protocol != 17)
        {
            return;
        }

        var udpOffset = ipOffset + ihlBytes;
        var sourcePort = (bytes[udpOffset] << 8) | bytes[udpOffset + 1];
        var destinationPort = (bytes[udpOffset + 2] << 8) | bytes[udpOffset + 3];
        var udpLength = (bytes[udpOffset + 4] << 8) | bytes[udpOffset + 5];
        if (udpLength < 8)
        {
            return;
        }

        var payloadOffset = udpOffset + 8;
        var payloadLength = udpLength - 8;
        if (payloadLength <= 0 || payloadOffset + payloadLength > bytes.Length)
        {
            return;
        }

        var payload = new byte[payloadLength];
        Buffer.BlockCopy(bytes, payloadOffset, payload, 0, payloadLength);
        packets.Add(new PcapUdpPayloadPacket(timestampTicks, ordinal, sourcePort, destinationPort, payload));
    }

    private static List<IReadOnlyList<byte[]>> GroupPacketsByTimestamp(IReadOnlyList<PcapUdpPayloadPacket> packets)
    {
        var groups = new List<IReadOnlyList<byte[]>>();
        var currentGroup = new List<byte[]>();
        ulong? currentTimestamp = null;

        foreach (var packet in packets)
        {
            if (currentTimestamp is null)
            {
                currentTimestamp = packet.TimestampTicks;
            }

            if (packet.TimestampTicks != currentTimestamp.Value)
            {
                groups.Add(currentGroup.ToArray());
                currentGroup.Clear();
                currentTimestamp = packet.TimestampTicks;
            }

            currentGroup.Add(packet.Payload);
        }

        if (currentGroup.Count > 0)
        {
            groups.Add(currentGroup.ToArray());
        }

        return groups;
    }

    private static byte[] RewriteTimeTag(byte[] payload, DateTime simulatedUtc)
    {
        if (payload.Length < 16 || payload[0] != 0x24)
        {
            return payload;
        }

        var prefixIsGroup = payload[1] == (byte)'G' && payload[2] == (byte)'R' && payload[3] == (byte)'P';
        var prefixIsMessage = payload[1] == (byte)'M' && payload[2] == (byte)'S' && payload[3] == (byte)'G';
        if (!prefixIsGroup && !prefixIsMessage)
        {
            return payload;
        }

        // Norbit GRP/MSG payloads carry a floating-point timestamp near the header.
        // Keep packet structure intact and only rewrite that value.
        var taggedPayload = (byte[])payload.Clone();
        var secondsOfDay = GetUtcSecondsOfDay(simulatedUtc);
        var timeBytes = BitConverter.GetBytes(secondsOfDay);
        Buffer.BlockCopy(timeBytes, 0, taggedPayload, 8, timeBytes.Length);
        return taggedPayload;
    }

    private static double GetUtcSecondsOfDay(DateTime utc)
    {
        var normalizedUtc = utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime();
        return normalizedUtc.TimeOfDay.TotalSeconds;
    }

    private readonly record struct PcapUdpPayloadPacket(ulong TimestampTicks, int Ordinal, int SourcePort, int DestinationPort, byte[] Payload);
}