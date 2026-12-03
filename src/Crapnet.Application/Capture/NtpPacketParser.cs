using Crapnet.Domain.Networking;

namespace Crapnet.Application.Capture;

public static class NtpPacketParser
{
    private const ushort StandardNtpPort = 123;
    private const int MinimumNtpHeaderLength = 48;

    public static bool TryParse(ReadOnlySpan<byte> payload, ushort srcPort, ushort dstPort, out NtpInfo ntpInfo)
    {
        ntpInfo = default;

        if (srcPort != StandardNtpPort && dstPort != StandardNtpPort) return false;
        if (payload.Length < MinimumNtpHeaderLength) return false;

        byte b0 = payload[0];
        byte li = (byte)((b0 >> 6) & 0x03);
        byte version = (byte)((b0 >> 3) & 0x07);
        byte modeByte = (byte)(b0 & 0x07);

        if (version < 1 || version > 4) return false;

        var mode = Enum.IsDefined(typeof(NtpMode), modeByte) ? (NtpMode)modeByte : NtpMode.Reserved;
        byte stratum = payload[1];
        sbyte poll = (sbyte)payload[2];
        sbyte precision = (sbyte)payload[3];

        ntpInfo = new NtpInfo(li, version, mode, stratum, poll, precision);
        return true;
    }
}
