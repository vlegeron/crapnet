using Crapnet.Domain.Networking;

namespace Crapnet.Infrastructure.Capture;

public static class L7ProtocolDetector
{
    public static ParsedProtocolInfo Detect(ReadOnlySpan<byte> payload, in PacketDescriptor descriptor)
    {
        if (payload.IsEmpty) return ParsedProtocolInfo.None;

        ushort srcPort = descriptor.SourcePort;
        ushort dstPort = descriptor.DestinationPort;

        // 1. DNS
        if (DnsPacketParser.TryParse(payload, srcPort, dstPort, out var dnsInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.Dns, Dns = dnsInfo };
        }

        // 2. TLS
        if (TlsPacketParser.TryParse(payload, srcPort, dstPort, out var tlsInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.Tls, Tls = tlsInfo };
        }

        // 3. HTTP
        if (HttpPacketParser.TryParse(payload, srcPort, dstPort, out var httpInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.Http, Http = httpInfo };
        }

        // 4. WebSocket (typically on HTTP/HTTPS ports or matching valid WS frame)
        if (WebSocketPacketParser.TryParse(payload, srcPort, dstPort, out var wsInfo))
        {
            return new ParsedProtocolInfo { Protocol = L7Protocol.WebSocket, WebSocket = wsInfo };
        }

        return ParsedProtocolInfo.None;
    }
}
