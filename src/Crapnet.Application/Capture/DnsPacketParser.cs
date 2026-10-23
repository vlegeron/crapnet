using System.Buffers.Binary;
using System.Text;
using Crapnet.Domain.Networking;

namespace Crapnet.Application.Capture;

public static class DnsPacketParser
{
    private const int DnsHeaderLength = 12;
    private const ushort StandardDnsPort = 53;

    public static bool TryParse(ReadOnlySpan<byte> payload, ushort srcPort, ushort dstPort, out DnsInfo dnsInfo)
    {
        dnsInfo = default;

        if (srcPort != StandardDnsPort && dstPort != StandardDnsPort) return false;
        if (payload.Length < DnsHeaderLength) return false;

        ushort txId = BinaryPrimitives.ReadUInt16BigEndian(payload[..2]);
        ushort flags = BinaryPrimitives.ReadUInt16BigEndian(payload[2..4]);
        bool isQuery = (flags & 0x8000) == 0;
        ushort qdCount = BinaryPrimitives.ReadUInt16BigEndian(payload[4..6]);

        string qName = string.Empty;
        ushort qType = 1;

        if (qdCount > 0 && payload.Length > DnsHeaderLength)
        {
            TryReadDomainName(payload, DnsHeaderLength, out qName, out var endOffset);
            if (endOffset + 2 <= payload.Length)
            {
                qType = BinaryPrimitives.ReadUInt16BigEndian(payload[endOffset..]);
            }
        }

        dnsInfo = new DnsInfo(txId, isQuery, qName, qType);
        return true;
    }

    private static bool TryReadDomainName(ReadOnlySpan<byte> payload, int startOffset, out string name, out int endOffset)
    {
        name = string.Empty;
        endOffset = startOffset;

        if (startOffset >= payload.Length) return false;

        var sb = new StringBuilder(64);
        var offset = startOffset;
        var jumps = 0;

        while (offset < payload.Length && jumps < 10)
        {
            byte len = payload[offset++];
            if (len == 0)
            {
                if (endOffset == startOffset) endOffset = offset;
                break;
            }

            if ((len & 0xC0) == 0xC0)
            {
                if (offset >= payload.Length) break;
                if (endOffset == startOffset) endOffset = offset + 1;

                int pointer = ((len & 0x3F) << 8) | payload[offset];
                if (pointer >= payload.Length) break;
                offset = pointer;
                jumps++;
                continue;
            }

            if (offset + len > payload.Length) break;

            if (sb.Length > 0) sb.Append('.');
            sb.Append(Encoding.ASCII.GetString(payload.Slice(offset, len)));
            offset += len;
        }

        if (endOffset == startOffset) endOffset = offset;
        name = sb.ToString();
        return name.Length > 0;
    }
}
