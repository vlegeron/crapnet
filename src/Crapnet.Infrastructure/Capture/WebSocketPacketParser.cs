using System.Buffers.Binary;
using Crapnet.Domain.Networking;

namespace Crapnet.Infrastructure.Capture;

public static class WebSocketPacketParser
{
    public static bool TryParse(ReadOnlySpan<byte> payload, ushort srcPort, ushort dstPort, out WebSocketInfo wsInfo)
    {
        wsInfo = default;

        if (payload.Length < 2) return false;

        byte b0 = payload[0];
        byte b1 = payload[1];

        bool isFin = (b0 & 0x80) != 0;
        byte opcodeByte = (byte)(b0 & 0x0F);

        if (!Enum.IsDefined(typeof(WebSocketOpcode), opcodeByte)) return false;

        var opcode = (WebSocketOpcode)opcodeByte;
        bool isMasked = (b1 & 0x80) != 0;
        int payloadLen = b1 & 0x7F;

        var headerSize = 2;

        if (payloadLen == 126)
        {
            if (payload.Length < 4) return false;
            payloadLen = BinaryPrimitives.ReadUInt16BigEndian(payload[2..4]);
            headerSize += 2;
        }
        else if (payloadLen == 127)
        {
            if (payload.Length < 10) return false;
            long longLen = BinaryPrimitives.ReadInt64BigEndian(payload[2..10]);
            payloadLen = (int)Math.Min(int.MaxValue, longLen);
            headerSize += 8;
        }

        if (isMasked) headerSize += 4;

        wsInfo = new WebSocketInfo(opcode, isFin, isMasked, payloadLen);
        return true;
    }
}
