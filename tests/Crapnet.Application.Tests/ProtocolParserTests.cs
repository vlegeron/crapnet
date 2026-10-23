using Crapnet.Application.Capture;
using Crapnet.Domain.Networking;
using Xunit;

namespace Crapnet.Application.Tests;

public class ProtocolParserTests
{
    [Fact]
    public void ParsesDnsQueryPacket()
    {
        byte[] payload = [
            0x12, 0x34, // TxID
            0x01, 0x00, // Flags (Query)
            0x00, 0x01, // QDCOUNT = 1
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // AN, NS, AR
            0x03, (byte)'w', (byte)'w', (byte)'w',
            0x07, (byte)'e', (byte)'x', (byte)'a', (byte)'m', (byte)'p', (byte)'l', (byte)'e',
            0x03, (byte)'c', (byte)'o', (byte)'m',
            0x00, // End
            0x00, 0x01 // QTYPE A
        ];

        bool parsed = DnsPacketParser.TryParse(payload, 53, 52100, out var dnsInfo);

        Assert.True(parsed);
        Assert.Equal((ushort)0x1234, dnsInfo.TransactionId);
        Assert.True(dnsInfo.IsQuery);
        Assert.Equal("www.example.com", dnsInfo.QuestionName);
    }

    [Fact]
    public void ParsesTlsClientHelloRecord()
    {
        byte[] payload = [
            0x16,       // Handshake (22)
            0x03, 0x03, // TLS 1.2
            0x00, 0x10, // Length
            0x01,       // HandshakeType: ClientHello (1)
            0x00, 0x00, 0x0C // Handshake length
        ];

        bool parsed = TlsPacketParser.TryParse(payload, 52100, 443, out var tlsInfo);

        Assert.True(parsed);
        Assert.Equal(TlsRecordType.Handshake, tlsInfo.RecordType);
        Assert.Equal(TlsHandshakeType.ClientHello, tlsInfo.HandshakeType);
    }

    [Fact]
    public void ParsesHttpRequest()
    {
        byte[] payload = "GET /api/v1/test HTTP/1.1\r\nHost: example.com\r\n\r\n"u8.ToArray();

        bool parsed = HttpPacketParser.TryParse(payload, 52100, 80, out var httpInfo);

        Assert.True(parsed);
        Assert.True(httpInfo.IsRequest);
        Assert.Equal("GET", httpInfo.MethodOrStatus);
        Assert.Equal("/api/v1/test", httpInfo.PathOrReason);
        Assert.Equal("example.com", httpInfo.Host);
    }

    [Fact]
    public void ParsesWebSocketFrame()
    {
        byte[] payload = [0x81, 0x05, (byte)'H', (byte)'e', (byte)'l', (byte)'l', (byte)'o'];

        bool parsed = WebSocketPacketParser.TryParse(payload, 52100, 8080, out var wsInfo);

        Assert.True(parsed);
        Assert.True(wsInfo.IsFin);
        Assert.Equal(WebSocketOpcode.Text, wsInfo.Opcode);
        Assert.Equal(5, wsInfo.PayloadLength);
    }

    [Fact]
    public void ParsesNtpClientPacket()
    {
        byte[] payload = new byte[48];
        payload[0] = 0x23; // LI=0, VN=4, Mode=3 (Client)
        payload[1] = 0;    // Stratum = 0
        payload[2] = 4;    // Poll = 4
        payload[3] = 236;  // Precision = -20

        bool parsed = NtpPacketParser.TryParse(payload, 52100, 123, out var ntpInfo);

        Assert.True(parsed);
        Assert.Equal((byte)4, ntpInfo.Version);
        Assert.Equal(NtpMode.Client, ntpInfo.Mode);
        Assert.Equal((byte)0, ntpInfo.Stratum);
    }
}
