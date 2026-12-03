using Crapnet.Domain.Networking;

namespace Crapnet.Application.Capture;

public static class L7ProtocolDetector
{
    public static ParsedProtocolInfo Detect(ReadOnlySpan<byte> payload, in PacketDescriptor descriptor)
    {
        if (payload.IsEmpty) return ParsedProtocolInfo.None;

        ushort srcPort = descriptor.SourcePort;
        ushort dstPort = descriptor.DestinationPort;

        // 1. NTP
        if (NtpPacketParser.TryParse(payload, srcPort, dstPort, out var ntpInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.Ntp, Ntp = ntpInfo };
        }

        // 2. DNS
        if (DnsPacketParser.TryParse(payload, srcPort, dstPort, out var dnsInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.Dns, Dns = dnsInfo };
        }

        // 3. TLS
        if (TlsPacketParser.TryParse(payload, srcPort, dstPort, out var tlsInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.Tls, Tls = tlsInfo };
        }

        // 4. HTTP
        if (HttpPacketParser.TryParse(payload, srcPort, dstPort, out var httpInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.Http, Http = httpInfo };
        }

        // 5. WebSocket
        if (WebSocketPacketParser.TryParse(payload, srcPort, dstPort, out var wsInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.WebSocket, WebSocket = wsInfo };
        }

        return ParsedProtocolInfo.None;
    }
}
