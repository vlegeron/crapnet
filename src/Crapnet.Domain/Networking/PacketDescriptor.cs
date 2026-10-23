namespace Crapnet.Domain.Networking;

/// <summary>
/// The facts about a captured packet that a rule can match on.
/// </summary>
public readonly record struct PacketDescriptor(
    LinkDirection Direction,
    TransportProtocol Protocol,
    Ipv4Address DeviceAddress,
    ushort DevicePort,
    Ipv4Address RemoteAddress,
    ushort RemotePort,
    int TotalLength,
    TcpFlags TcpFlags,
    uint SequenceNumber = 0,
    uint AckNumber = 0)
{
    public Ipv4Address SourceAddress
        => Direction == LinkDirection.Uplink ? DeviceAddress : RemoteAddress;

    public Ipv4Address DestinationAddress
        => Direction == LinkDirection.Uplink ? RemoteAddress : DeviceAddress;

    public ushort SourcePort => Direction == LinkDirection.Uplink ? DevicePort : RemotePort;
    public ushort DestinationPort => Direction == LinkDirection.Uplink ? RemotePort : DevicePort;

    public bool HasPorts => Protocol.HasPorts();
}
