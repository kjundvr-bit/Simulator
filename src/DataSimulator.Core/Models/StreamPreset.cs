namespace DataSimulator.Core.Models;

public sealed class StreamPreset
{
    public required string DisplayName { get; init; }
    public required MessageType MessageType { get; init; }
    public int DefaultUpdateRateHz { get; init; } = 50;

    public override string ToString() => DisplayName;

    public override bool Equals(object? obj) => obj is StreamPreset other && MessageType == other.MessageType;

    public override int GetHashCode() => MessageType.GetHashCode();

    public static IReadOnlyList<StreamPreset> All { get; } =
    [
        new StreamPreset { DisplayName = "Navigation GGA+HDT", MessageType = MessageType.GgaHdt, DefaultUpdateRateHz = 50 },
        new StreamPreset { DisplayName = "Motion TSS1", MessageType = MessageType.Tss1, DefaultUpdateRateHz = 50 },
        new StreamPreset { DisplayName = "Sonar S7K", MessageType = MessageType.S7k, DefaultUpdateRateHz = 12 },
    ];

    public static StreamPreset? FromMessageType(MessageType messageType)
    {
        return All.FirstOrDefault(p => p.MessageType == messageType);
    }
}
