using System.Text;
using Crapnet.Domain.Networking;

namespace Crapnet.Application.Capture;

public sealed record CapturedPacketSnapshot
{
    public required long SequenceNumber { get; init; }
    public DateTimeOffset Timestamp { get; init; }
    public long TimestampMs { get; init; }
    public required PacketDescriptor Descriptor { get; init; }
    public required ParsedProtocolInfo ProtocolInfo { get; init; }
    public required byte[] PayloadSnapshot { get; init; }
    public required int TotalLength { get; init; }
    public required string EffectBadge { get; init; }
    public string RuleName { get; init; } = string.Empty;

    public long? AckedPacketIndex { get; init; }
    public bool IsReassembledPduSegment { get; init; }

    public string TcpFlagsText
    {
        get
        {
            if (Descriptor.Protocol != TransportProtocol.Tcp || Descriptor.TcpFlags == TcpFlags.None)
                return string.Empty;

            var flags = Descriptor.TcpFlags;
            var list = new List<string>(4);
            if (flags.HasFlag(TcpFlags.Syn)) list.Add("SYN");
            if (flags.HasFlag(TcpFlags.Ack)) list.Add("ACK");
            if (flags.HasFlag(TcpFlags.Psh)) list.Add("PSH");
            if (flags.HasFlag(TcpFlags.Rst)) list.Add("RST");
            if (flags.HasFlag(TcpFlags.Fin)) list.Add("FIN");
            if (flags.HasFlag(TcpFlags.Urg)) list.Add("URG");

            return string.Join(", ", list);
        }
    }

    public string SequenceSummary
    {
        get
        {
            if (Descriptor.Protocol == TransportProtocol.Tcp)
            {
                var parts = new List<string>(2);

                if (AckedPacketIndex.HasValue)
                {
                    parts.Add($"ACK to #{AckedPacketIndex.Value}");
                }

                if (IsReassembledPduSegment)
                {
                    parts.Add("Reassembled PDU segment");
                }

                return parts.Count > 0 ? string.Join(", ", parts) : string.Empty;
            }

            if (ProtocolInfo.Protocol == L7Protocol.Dns && ProtocolInfo.Dns.HasValue)
            {
                return $"DNS TxID=0x{ProtocolInfo.Dns.Value.TransactionId:X4}";
            }

            if (ProtocolInfo.Protocol == L7Protocol.Tls && ProtocolInfo.Tls.HasValue)
            {
                return $"TLS {ProtocolInfo.Tls.Value.RecordType}";
            }

            return string.Empty;
        }
    }

    public string FormattedTime => Timestamp != default
        ? Timestamp.ToLocalTime().ToString("HH:mm:ss.fff")
        : TimeSpan.FromMilliseconds(TimestampMs).ToString(@"hh\:mm\:ss\.fff");

    public string ProtocolSummary => ProtocolInfo.Summary.Length > 0
        ? ProtocolInfo.Summary
        : Descriptor.Protocol.ToString().ToUpperInvariant();

    public string BadgeColor => EffectBadge switch
    {
        "Passed" => "#7AF0A0",                              // Accent Green
        string s when s.StartsWith("Dropped") => "#FF6A5C",  // Danger Red
        string s when s.StartsWith("Delayed") => "#FFB86A",  // Warn Amber
        string s when s.StartsWith("Reset") => "#FF6A5C",    // Danger Red
        string s when s.StartsWith("Tampered") => "#C586C0", // Purple
        string s when s.StartsWith("Duplicated") => "#6AB8FF", // Info Blue
        string s when s.StartsWith("Blocked") => "#8A94A6",   // Muted Gray
        _ => "#E6EDF3"
    };

    public string RowBackground => EffectBadge switch
    {
        "Passed" => "Transparent",
        string s when s.StartsWith("Dropped") => "#24FF6A5C",   // Subtle Red Wash
        string s when s.StartsWith("Delayed") => "#24FFB86A",   // Subtle Amber Wash
        string s when s.StartsWith("Reset") => "#24FF6A5C",     // Subtle Red Wash
        string s when s.StartsWith("Tampered") => "#24C586C0",  // Subtle Purple Wash
        string s when s.StartsWith("Duplicated") => "#246AB8FF",// Subtle Blue Wash
        string s when s.StartsWith("Blocked") => "#188A94A6",    // Subtle Gray Wash
        _ => "Transparent"
    };

    public string PayloadHexAndAscii
    {
        get
        {
            if (PayloadSnapshot is null || PayloadSnapshot.Length == 0)
                return "No payload bytes captured.";

            var sb = new StringBuilder(PayloadSnapshot.Length * 5);
            int length = PayloadSnapshot.Length;

            for (int i = 0; i < length; i += 16)
            {
                sb.Append($"{i:X4}  ");

                for (int j = 0; j < 16; j++)
                {
                    if (i + j < length)
                        sb.Append($"{PayloadSnapshot[i + j]:X2} ");
                    else
                        sb.Append("   ");

                    if (j == 7) sb.Append(" ");
                }

                sb.Append(" ");

                for (int j = 0; j < 16 && (i + j) < length; j++)
                {
                    byte b = PayloadSnapshot[i + j];
                    sb.Append(b >= 32 && b <= 126 ? (char)b : '.');
                }

                if (i + 16 < length) sb.AppendLine();
            }

            return sb.ToString();
        }
    }
}
