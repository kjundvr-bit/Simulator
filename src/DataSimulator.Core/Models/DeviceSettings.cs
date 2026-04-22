using System.Collections.ObjectModel;
using System.Globalization;

namespace DataSimulator.Core.Models;

public sealed class DeviceSettings
{
    public string Name { get; set; } = "Device 1";

    public double StartLatitudeDeg { get; set; } = 47.6205;
    public double StartLongitudeDeg { get; set; } = -122.3493;
    public double EllipsoidHeightM { get; set; } = 0;
    public double HeightOscillationM { get; set; } = 0;

    public double HeadingDegTrue { get; set; } = 90;
    public double SpeedKnots { get; set; } = 5;

    public MotionMode MotionMode { get; set; } = MotionMode.Sine;
    public double PitchAmplitudeDeg { get; set; } = 2;
    public double RollAmplitudeDeg { get; set; } = 3;
    public double HeaveAmplitudeM { get; set; } = 0.5;
    public double MotionFrequencyHz { get; set; } = 0.2;

    public char Tss1Status { get; set; } = 'F';

    public SonarSettings Sonar { get; set; } = new();

    public ObservableCollection<StreamSettings> Streams { get; set; } =
    [
        new StreamSettings { Name = "Navigation GGA+HDT", MessageType = MessageType.GgaHdt, TransportType = TransportType.Udp, Port = 10110, UpdateRateHz = 50 },
        new StreamSettings { Name = "Motion TSS1", MessageType = MessageType.Tss1, TransportType = TransportType.Udp, Port = 10111, UpdateRateHz = 50 },
        new StreamSettings { Name = "Sonar S7K", MessageType = MessageType.S7k, TransportType = TransportType.Udp, Port = 10112, UpdateRateHz = 12 },
    ];

    public void NormalizeStreams()
    {
        if (Streams.Count == 0)
        {
            Streams =
            [
                new StreamSettings { Name = "Navigation GGA+HDT", MessageType = MessageType.GgaHdt, TransportType = TransportType.Udp, Port = 10110, UpdateRateHz = 50 },
                new StreamSettings { Name = "Motion TSS1", MessageType = MessageType.Tss1, TransportType = TransportType.Udp, Port = 10111, UpdateRateHz = 50 },
                new StreamSettings { Name = "Sonar S7K", MessageType = MessageType.S7k, TransportType = TransportType.Udp, Port = 10112, UpdateRateHz = 12 },
            ];
            return;
        }

        var existingCombined = Streams.FirstOrDefault(stream => stream.MessageType == MessageType.GgaHdt);
        if (existingCombined is null)
        {
            var ggaStream = Streams.FirstOrDefault(stream => stream.MessageType == MessageType.Gga);
            var hdtStream = Streams.FirstOrDefault(stream => stream.MessageType == MessageType.Hdt);

            if (ggaStream is not null || hdtStream is not null)
            {
                var source = ggaStream ?? hdtStream!;
                var combinedStream = new StreamSettings
                {
                    Name = "Navigation GGA+HDT",
                    MessageType = MessageType.GgaHdt,
                    TransportType = source.TransportType,
                    Enabled = (ggaStream?.Enabled ?? false) || (hdtStream?.Enabled ?? false),
                    Host = source.Host,
                    MulticastGroup = source.MulticastGroup,
                    Port = source.Port,
                    SerialPortName = source.SerialPortName,
                    BaudRate = source.BaudRate,
                    UpdateRateHz = Math.Max(ggaStream?.UpdateRateHz ?? 0, hdtStream?.UpdateRateHz ?? 0)
                };

                var insertIndex = Math.Min(
                    ggaStream is null ? int.MaxValue : Streams.IndexOf(ggaStream),
                    hdtStream is null ? int.MaxValue : Streams.IndexOf(hdtStream));

                if (ggaStream is not null)
                {
                    Streams.Remove(ggaStream);
                }

                if (hdtStream is not null)
                {
                    Streams.Remove(hdtStream);
                }

                Streams.Insert(insertIndex == int.MaxValue ? 0 : insertIndex, combinedStream);
            }
        }

        if (!Streams.Any(stream => stream.MessageType == MessageType.Tss1))
        {
            Streams.Add(new StreamSettings { Name = "Motion TSS1", MessageType = MessageType.Tss1, TransportType = TransportType.Udp, Port = 10111, UpdateRateHz = 50 });
        }

        if (!Streams.Any(stream => stream.MessageType == MessageType.S7k))
        {
            Streams.Add(new StreamSettings { Name = "Sonar S7K", MessageType = MessageType.S7k, TransportType = TransportType.Udp, Port = 10112, UpdateRateHz = 12 });
        }
    }

    public void ValidateConfiguration()
    {
        if (StartLatitudeDeg < -90 || StartLatitudeDeg > 90)
        {
            throw new InvalidOperationException("Start latitude must be between -90 and 90 degrees.");
        }

        if (StartLongitudeDeg < -180 || StartLongitudeDeg > 180)
        {
            throw new InvalidOperationException("Start longitude must be between -180 and 180 degrees.");
        }

        if (HeadingDegTrue < 0 || HeadingDegTrue >= 360)
        {
            throw new InvalidOperationException("Heading must be between 0 and less than 360 degrees true.");
        }

        if (SpeedKnots < 0)
        {
            throw new InvalidOperationException("Speed must be greater than or equal to 0 knots.");
        }

        if (MotionFrequencyHz < 0)
        {
            throw new InvalidOperationException("Motion frequency must be greater than or equal to 0 Hz.");
        }

        if (string.IsNullOrWhiteSpace(Tss1Status.ToString()) || Tss1Status == '\0')
        {
            throw new InvalidOperationException("TSS1 status must be a single character.");
        }

        Sonar.ValidateConfiguration();

        foreach (var stream in Streams)
        {
            stream.ValidateConfiguration();
        }
    }
}
