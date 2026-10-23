using System.Buffers.Binary;
using System.Text;
using Crapnet.Domain.Networking;

namespace Crapnet.Infrastructure.Capture;

public static class TlsPacketParser
{
    private const int TlsRecordHeaderLength = 5;

    public static bool TryParse(ReadOnlySpan<byte> payload, ushort srcPort, ushort dstPort, out TlsInfo tlsInfo)
    {
        tlsInfo = default;

        // TLS HTTPS port check or TLS record type validation
        if (payload.Length < TlsRecordHeaderLength) return false;

        byte recordTypeByte = payload[0];
        if (!Enum.IsDefined(typeof(TlsRecordType), recordTypeByte)) return false;

        var recordType = (TlsRecordType)recordTypeByte;
        ushort version = BinaryPrimitives.ReadUInt16BigEndian(payload[1..3]);

        // TLS Major version must be 3 (SSL 3.0 / TLS 1.0 / 1.1 / 1.2 / 1.3)
        if ((version >> 8) != 3) return false;

        ushort length = BinaryPrimitives.ReadUInt16BigEndian(payload[3..5]);
        if (length == 0 || length > 16384 + 2048) return false;

        TlsHandshakeType? handshakeType = null;
        string sni = string.Empty;

        if (recordType == TlsRecordType.Handshake && payload.Length >= TlsRecordHeaderLength + 4)
        {
            byte hsTypeByte = payload[5];
            if (Enum.IsDefined(typeof(TlsHandshakeType), hsTypeByte))
            {
                handshakeType = (TlsHandshakeType)hsTypeByte;

                if (handshakeType == TlsHandshakeType.ClientHello)
                {
                    TryExtractSni(payload[5..], out sni);
                }
            }
        }

        tlsInfo = new TlsInfo(recordType, handshakeType, version, sni);
        return true;
    }

    private static bool TryExtractSni(ReadOnlySpan<byte> handshakeSpan, out string sni)
    {
        sni = string.Empty;

        // Handshake header (4 bytes) + ClientHello version (2) + Random (32) = 38 bytes
        if (handshakeSpan.Length < 38) return false;

        var offset = 38;

        // Session ID length (1 byte)
        if (offset >= handshakeSpan.Length) return false;
        byte sessionIdLen = handshakeSpan[offset++];
        offset += sessionIdLen;

        // Cipher Suites length (2 bytes)
        if (offset + 2 > handshakeSpan.Length) return false;
        ushort cipherSuitesLen = BinaryPrimitives.ReadUInt16BigEndian(handshakeSpan[offset..]);
        offset += 2 + cipherSuitesLen;

        // Compression Methods length (1 byte)
        if (offset >= handshakeSpan.Length) return false;
        byte compMethodsLen = handshakeSpan[offset++];
        offset += compMethodsLen;

        // Extensions length (2 bytes)
        if (offset + 2 > handshakeSpan.Length) return false;
        ushort extensionsLen = BinaryPrimitives.ReadUInt16BigEndian(handshakeSpan[offset..]);
        offset += 2;

        var extensionsEnd = Math.Min(handshakeSpan.Length, offset + extensionsLen);

        while (offset + 4 <= extensionsEnd)
        {
            ushort extType = BinaryPrimitives.ReadUInt16BigEndian(handshakeSpan[offset..]);
            ushort extLen = BinaryPrimitives.ReadUInt16BigEndian(handshakeSpan[(offset + 2)..]);
            offset += 4;

            if (extType == 0) // server_name extension
            {
                if (offset + extLen <= extensionsEnd && extLen >= 5)
                {
                    // server_name_list length (2) + server_name_type (1, 0=host_name) + name_length (2)
                    ushort nameLen = BinaryPrimitives.ReadUInt16BigEndian(handshakeSpan[(offset + 3)..]);
                    if (offset + 5 + nameLen <= extensionsEnd)
                    {
                        sni = Encoding.ASCII.GetString(handshakeSpan.Slice(offset + 5, nameLen));
                        return true;
                    }
                }
            }

            offset += extLen;
        }

        return false;
    }
}
