namespace Crapnet.Domain.Networking;

public enum L7Protocol
{
    None = 0,
    Dns,
    Tls,
    Http,
    WebSocket,
    Ntp,
}

public readonly record struct DnsInfo(
    ushort TransactionId,
    bool IsQuery,
    string QuestionName,
    ushort QuestionType);

public enum TlsRecordType : byte
{
    ChangeCipherSpec = 20,
    Alert = 21,
    Handshake = 22,
    ApplicationData = 23,
    Heartbeat = 24,
}

public enum TlsHandshakeType : byte
{
    HelloRequest = 0,
    ClientHello = 1,
    ServerHello = 2,
    Certificate = 11,
    ServerKeyExchange = 12,
    CertificateRequest = 13,
    ServerHelloDone = 14,
    CertificateVerify = 15,
    ClientKeyExchange = 16,
    Finished = 20,
}

public readonly record struct TlsInfo(
    TlsRecordType RecordType,
    TlsHandshakeType? HandshakeType,
    ushort Version,
    string Sni);

public readonly record struct HttpInfo(
    bool IsRequest,
    string MethodOrStatus,
    string PathOrReason,
    string Host);

public enum WebSocketOpcode : byte
{
    Continuation = 0x0,
    Text = 0x1,
    Binary = 0x2,
    Close = 0x8,
    Ping = 0x9,
    Pong = 0xA,
}

public readonly record struct WebSocketInfo(
    WebSocketOpcode Opcode,
    bool IsFin,
    bool IsMasked,
    int PayloadLength);

public enum NtpMode : byte
{
    Reserved = 0,
    SymmetricActive = 1,
    SymmetricPassive = 2,
    Client = 3,
    Server = 4,
    Broadcast = 5,
    Control = 6,
    Private = 7,
}

public readonly record struct NtpInfo(
    byte LeapIndicator,
    byte Version,
    NtpMode Mode,
    byte Stratum,
    sbyte PollInterval,
    sbyte Precision);

public readonly record struct ParsedProtocolInfo
{
    public L7Protocol Protocol { get; init; }
    public DnsInfo? Dns { get; init; }
    public TlsInfo? Tls { get; init; }
    public HttpInfo? Http { get; init; }
    public WebSocketInfo? WebSocket { get; init; }
    public NtpInfo? Ntp { get; init; }

    public static ParsedProtocolInfo None => default;

    public string Summary => Protocol switch
    {
        L7Protocol.Dns when Dns.HasValue => $"DNS {(Dns.Value.IsQuery ? "Query" : "Response")} 0x{Dns.Value.TransactionId:X4} {Dns.Value.QuestionName}",
        L7Protocol.Tls when Tls.HasValue => $"TLS {Tls.Value.RecordType}{(Tls.Value.HandshakeType.HasValue ? $" ({Tls.Value.HandshakeType.Value})" : "")}{(string.IsNullOrEmpty(Tls.Value.Sni) ? "" : $" SNI={Tls.Value.Sni}")}",
        L7Protocol.Http when Http.HasValue => $"HTTP {Http.Value.MethodOrStatus} {Http.Value.PathOrReason}",
        L7Protocol.WebSocket when WebSocket.HasValue => $"WS {WebSocket.Value.Opcode} ({(WebSocket.Value.IsFin ? "FIN" : "Cont")}, {WebSocket.Value.PayloadLength}B)",
        L7Protocol.Ntp when Ntp.HasValue => $"NTP v{Ntp.Value.Version} {Ntp.Value.Mode} (Stratum {Ntp.Value.Stratum})",
        _ => string.Empty,
    };
}
