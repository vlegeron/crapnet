using System.Buffers.Binary;
using Crapnet.Domain.Networking;

namespace Crapnet.Infrastructure.Capture;

public static class Ipv4PacketParser
{
    public const int MinimumIpv4HeaderLength = 20;

    private const int MinimumTcpHeaderLength = 20;
    private const int UdpHeaderLength = 8;

    public static bool TryParse(
        ReadOnlySpan<byte> packet,
        Ipv4Subnet deviceSubnet,
        out PacketDescriptor descriptor,
        out int payloadOffset,
        out int payloadLength)
    {
        descriptor = default;
        payloadOffset = 0;
        payloadLength = 0;

        if (packet.Length < MinimumIpv4HeaderLength) return false;
        if ((packet[0] >> 4) != 4) return false;

        var headerLength = (packet[0] & 0x0F) * 4;
        if (headerLength < MinimumIpv4HeaderLength || headerLength > packet.Length) return false;

        var declaredLength = BinaryPrimitives.ReadUInt16BigEndian(packet[2..]);
        var totalLength = declaredLength >= headerLength && declaredLength <= packet.Length
            ? declaredLength
            : packet.Length;

        var source = Ipv4Address.FromNetworkOrder(BinaryPrimitives.ReadUInt32LittleEndian(packet[12..]));
        var destination = Ipv4Address.FromNetworkOrder(BinaryPrimitives.ReadUInt32LittleEndian(packet[16..]));

        var protocol = ToTransportProtocol(packet[9]);

        var fragmentOffset = BinaryPrimitives.ReadUInt16BigEndian(packet[6..]) & 0x1FFF;
        var hasTransportHeader = fragmentOffset == 0;

        ushort sourcePort = 0;
        ushort destinationPort = 0;
        uint sequenceNumber = 0;
        uint ackNumber = 0;
        var flags = TcpFlags.None;

        payloadOffset = headerLength;
        payloadLength = totalLength - headerLength;

        if (hasTransportHeader && protocol == TransportProtocol.Tcp)
        {
            if (totalLength - headerLength < MinimumTcpHeaderLength) return false;

            var tcp = packet[headerLength..totalLength];
            sourcePort = BinaryPrimitives.ReadUInt16BigEndian(tcp);
            destinationPort = BinaryPrimitives.ReadUInt16BigEndian(tcp[2..]);
            sequenceNumber = BinaryPrimitives.ReadUInt32BigEndian(tcp[4..]);
            ackNumber = BinaryPrimitives.ReadUInt32BigEndian(tcp[8..]);

            var dataOffset = (tcp[12] >> 4) * 4;
            if (dataOffset < MinimumTcpHeaderLength || dataOffset > tcp.Length) return false;

            flags = ToTcpFlags(tcp[13]);
            payloadOffset = headerLength + dataOffset;
            payloadLength = totalLength - payloadOffset;
        }
        else if (hasTransportHeader && protocol == TransportProtocol.Udp)
        {
            if (totalLength - headerLength < UdpHeaderLength) return false;

            var udp = packet[headerLength..totalLength];
            sourcePort = BinaryPrimitives.ReadUInt16BigEndian(udp);
            destinationPort = BinaryPrimitives.ReadUInt16BigEndian(udp[2..]);

            payloadOffset = headerLength + UdpHeaderLength;
            payloadLength = totalLength - payloadOffset;
        }

        LinkDirection direction;
        Ipv4Address deviceAddress;
        Ipv4Address remoteAddress;
        ushort devicePort;
        ushort remotePort;

        if (deviceSubnet.Contains(source))
        {
            direction = LinkDirection.Uplink;
            deviceAddress = source;
            devicePort = sourcePort;
            remoteAddress = destination;
            remotePort = destinationPort;
        }
        else
        {
            direction = LinkDirection.Downlink;
            deviceAddress = destination;
            devicePort = destinationPort;
            remoteAddress = source;
            remotePort = sourcePort;
        }

        descriptor = new PacketDescriptor(
            direction,
            protocol,
            deviceAddress,
            devicePort,
            remoteAddress,
            remotePort,
            totalLength,
            flags,
            sequenceNumber,
            ackNumber);

        return true;
    }

    public static TransportProtocol ToTransportProtocol(byte protocolNumber) => protocolNumber switch
    {
        1 => TransportProtocol.Icmp,
        6 => TransportProtocol.Tcp,
        17 => TransportProtocol.Udp,
        _ => TransportProtocol.Other,
    };

    public static TcpFlags ToTcpFlags(byte headerByte) => (TcpFlags)(headerByte & 0x3F);
}
