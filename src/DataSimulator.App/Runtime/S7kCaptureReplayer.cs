using System.IO;

namespace DataSimulator.App.Runtime;

public sealed class S7kCaptureReplayer : ISonarDatagramSource
{
    private static readonly HashSet<uint> SupportedSonarRecordTypes = [7000u, 7004u, 7007u, 7027u, 7200u, 7610u];

    private readonly FileStream _stream;
    private readonly IReadOnlyList<S7kFrameIndex> _startupFrames;
    private readonly IReadOnlyList<IReadOnlyList<S7kFrameIndex>> _pingGroups;
    private readonly object _syncRoot = new();
    private bool _startupFramesEmitted;
    private int _nextGroupIndex;

    private S7kCaptureReplayer(string sourcePath, FileStream stream, IReadOnlyList<S7kFrameIndex> startupFrames, IReadOnlyList<IReadOnlyList<S7kFrameIndex>> pingGroups)
    {
        SourcePath = sourcePath;
        _stream = stream;
        _startupFrames = startupFrames;
        _pingGroups = pingGroups;
    }

    public string SourcePath { get; }

    public string Description => $"raw S7K replay ({Path.GetFileName(SourcePath)})";

    public int FrameCount => _startupFrames.Count + _pingGroups.Sum(group => group.Count);

    public int PingGroupCount => _pingGroups.Count;

    public static bool TryCreate(string sourcePath, out S7kCaptureReplayer? replayer, out string? error)
    {
        replayer = null;
        error = null;

        if (!File.Exists(sourcePath))
        {
            error = $"S7K capture file was not found: {sourcePath}";
            return false;
        }

        FileStream? scanStream = null;
        FileStream? replayStream = null;

        try
        {
            scanStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var sonarFrames = ScanFrames(scanStream);
            var startupFrames = sonarFrames.Where(frame => frame.RecordType == 7200u).ToArray();
            var pingGroups = GroupPingFrames(sonarFrames.Where(frame => frame.RecordType != 7200u));

            if (startupFrames.Length == 0 && pingGroups.Count == 0)
            {
                error = $"No supported sonar S7K records were found in capture file: {sourcePath}";
                return false;
            }

            replayStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            replayer = new S7kCaptureReplayer(sourcePath, replayStream, startupFrames, pingGroups);
            replayStream = null;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Failed to initialize S7K capture replay: {ex.Message}";
            return false;
        }
        finally
        {
            scanStream?.Dispose();
            replayStream?.Dispose();
        }
    }

    public IReadOnlyList<byte[]> GetNextDatagrams(DateTime simulatedUtc, DateTime lastZdaUtc)
    {
        lock (_syncRoot)
        {
            var datagrams = new List<byte[]>();

            if (!_startupFramesEmitted)
            {
                datagrams.AddRange(_startupFrames.Select(ReadFrame));
                _startupFramesEmitted = true;
            }

            if (_pingGroups.Count == 0)
            {
                return datagrams;
            }

            var group = _pingGroups[_nextGroupIndex];
            _nextGroupIndex = (_nextGroupIndex + 1) % _pingGroups.Count;
            datagrams.AddRange(group.Select(ReadFrame));
            return datagrams;
        }
    }

    public void Dispose()
    {
        _stream.Dispose();
    }

    private byte[] ReadFrame(S7kFrameIndex frame)
    {
        var payload = new byte[frame.Length];

        _stream.Position = frame.Offset;
        var bytesRead = 0;
        while (bytesRead < payload.Length)
        {
            var read = _stream.Read(payload, bytesRead, payload.Length - bytesRead);
            if (read == 0)
            {
                throw new IOException("Unexpected end of S7K file while reading a frame.");
            }

            bytesRead += read;
        }

        return payload;
    }

    private static List<S7kFrameIndex> ScanFrames(Stream stream)
    {
        var frames = new List<S7kFrameIndex>(8192);
        var header = new byte[64];

        while (stream.Position + 64 <= stream.Length)
        {
            var startOffset = stream.Position;
            if (!TryReadExact(stream, header, header.Length))
            {
                break;
            }

            var looksLikeFrame = header[0] == 0x05 &&
                                 header[1] == 0x00 &&
                                 header[4] == 0xFF &&
                                 header[5] == 0xFF &&
                                 header[6] == 0x00 &&
                                 header[7] == 0x00;

            if (!looksLikeFrame)
            {
                stream.Position = startOffset + 1;
                continue;
            }

            var frameLength = BitConverter.ToInt32(header, 8);
            var remaining = stream.Length - startOffset;
            if (frameLength < 64 || frameLength > remaining)
            {
                stream.Position = startOffset + 1;
                continue;
            }

            var recordType = BitConverter.ToUInt32(header, 32);
            if (SupportedSonarRecordTypes.Contains(recordType))
            {
                frames.Add(new S7kFrameIndex(startOffset, frameLength, recordType));
            }

            stream.Position = startOffset + frameLength;
        }

        return frames;
    }

    private static List<IReadOnlyList<S7kFrameIndex>> GroupPingFrames(IEnumerable<S7kFrameIndex> frames)
    {
        var groups = new List<IReadOnlyList<S7kFrameIndex>>();
        var currentGroup = new List<S7kFrameIndex>();

        foreach (var frame in frames)
        {
            if (frame.RecordType == 7000u && currentGroup.Count > 0)
            {
                groups.Add(currentGroup.ToArray());
                currentGroup.Clear();
            }

            currentGroup.Add(frame);
        }

        if (currentGroup.Count > 0)
        {
            groups.Add(currentGroup.ToArray());
        }

        return groups;
    }

    private static bool TryReadExact(Stream stream, byte[] buffer, int count)
    {
        var bytesRead = 0;
        while (bytesRead < count)
        {
            var read = stream.Read(buffer, bytesRead, count - bytesRead);
            if (read == 0)
            {
                return false;
            }

            bytesRead += read;
        }

        return true;
    }

    private readonly record struct S7kFrameIndex(long Offset, int Length, uint RecordType);
}