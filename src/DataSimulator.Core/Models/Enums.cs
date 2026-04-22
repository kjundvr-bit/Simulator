namespace DataSimulator.Core.Models;

public enum MessageType
{
    GgaHdt,
    Gga,
    Hdt,
    Tss1,
    S7k
}

public enum TransportType
{
    Udp,
    TcpServer,
    MulticastUdp,
    Serial
}

public enum MotionMode
{
    Fixed,
    Sine
}

public enum SonarOutputMode
{
    Auto,
    PcapNetworkReplay,
    RawS7kReplay,
    SyntheticPlaceholder
}
