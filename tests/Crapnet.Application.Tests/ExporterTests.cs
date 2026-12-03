using Crapnet.Application.Capture;
using Crapnet.Application.Export;
using Crapnet.Domain.Networking;
using Xunit;

namespace Crapnet.Application.Tests;

public class ExporterTests
{
    [Fact]
    public async Task ExportsPcapHeaderAndPacketData()
    {
        var descriptor = new PacketDescriptor(LinkDirection.Uplink, TransportProtocol.Tcp, Ipv4Address.Parse("192.168.137.42"), 50000, Ipv4Address.Parse("8.8.8.8"), 443, 60, TcpFlags.Syn);
        var snapshot = new CapturedPacketSnapshot
        {
            SequenceNumber = 1,
            TimestampMs = 1000,
            Descriptor = descriptor,
            ProtocolInfo = ParsedProtocolInfo.None,
            PayloadSnapshot = [0x45, 0x00, 0x00, 0x3C],
            TotalLength = 60,
            EffectBadge = "Passed",
            RuleName = string.Empty
        };

        using var ms = new MemoryStream();
        await PcapExporter.ExportToPcapAsync([snapshot], ms);

        byte[] pcapBytes = ms.ToArray();

        // Check PCAP magic number 0xa1b2c3d4 (little endian: d4 c3 b2 a1)
        Assert.True(pcapBytes.Length > 24 + 16);
        Assert.Equal(0xd4, pcapBytes[0]);
        Assert.Equal(0xc3, pcapBytes[1]);
        Assert.Equal(0xb2, pcapBytes[2]);
        Assert.Equal(0xa1, pcapBytes[3]);
    }

    [Fact]
    public async Task ExportsCsvHeaderAndRows()
    {
        var descriptor = new PacketDescriptor(LinkDirection.Uplink, TransportProtocol.Tcp, Ipv4Address.Parse("192.168.137.42"), 50000, Ipv4Address.Parse("8.8.8.8"), 443, 60, TcpFlags.Syn);
        var snapshot = new CapturedPacketSnapshot
        {
            SequenceNumber = 1,
            TimestampMs = 1000,
            Descriptor = descriptor,
            ProtocolInfo = ParsedProtocolInfo.None,
            PayloadSnapshot = [0x45, 0x00],
            TotalLength = 60,
            EffectBadge = "Passed",
            RuleName = "Test Rule"
        };

        using var ms = new MemoryStream();
        await PcapExporter.ExportToCsvAsync([snapshot], ms);

        ms.Position = 0;
        using var reader = new StreamReader(ms);
        string? header = await reader.ReadLineAsync();
        string? row = await reader.ReadLineAsync();

        Assert.NotNull(header);
        Assert.StartsWith("Index,TimestampMs,Direction", header);
        Assert.NotNull(row);
        Assert.Contains("Passed", row);
        Assert.Contains("Test Rule", row);
    }
}
