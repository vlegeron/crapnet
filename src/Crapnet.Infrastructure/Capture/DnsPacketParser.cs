using System.Buffers.Binary;
using System.Text;
using Crapnet.Domain.Networking;

namespace Crapnet.Infrastructure.Capture;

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
        ushort qType = 1; // Default A record

        if (qdCount > 0 && payload.Length > DnsHeaderLength)
        {
            var offset = DnsHeaderLength;
            var sb = new StringBuilder(64);

            while (offset < payload.Length)
            {
                byte len = payload[offset++];
                if (len == 0) break; // End of QNAME

                // Compression pointer check (top 2 bits set)
                if ((len & 0xC0) == 0xC0)
                {
                    offset++; // Skip pointer byte
                    break;
                }

                if (offset + len > payload.Length) break;

                if (sb.Length > 0) sb.Append('.');
                sb.Append(Encoding.ASCII.GetString(payload.Slice(offset, len)));
                offset += len;
            }

            qName = sb.ToString();

            if (offset + 2 <= payload.Length)
            {
                qType = BinaryPrimitives.ReadUInt16BigEndian(payload[offset..]);
            }
        }

        dnsInfo = new DnsInfo(txId, isQuery, qName, qType);
        return true;
    }
}
