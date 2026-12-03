using System.Text;
using Crapnet.Application.Capture;

namespace Crapnet.Application.Export;

public static class PcapExporter
{
    private static readonly byte[] DummyEthernetHeader = [
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // Dst MAC
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // Src MAC
        0x08, 0x00                          // Type: IPv4 (0x0800)
    ];

    public static async Task ExportToPcapAsync(IEnumerable<CapturedPacketSnapshot> snapshots, Stream outputStream, CancellationToken cancellationToken = default)
    {
        using var writer = new BinaryWriter(outputStream, Encoding.UTF8, leaveOpen: true);

        // Global Header (24 bytes)
        writer.Write(0xa1b2c3d4u); // Magic number
        writer.Write((ushort)2);   // Version major
        writer.Write((ushort)4);   // Version minor
        writer.Write(0);           // Thiszone
        writer.Write(0u);          // Sigfigs
        writer.Write(65535u);      // Snaplen
        writer.Write(1u);          // Network: DLT_EN10MB (Ethernet = 1)

        foreach (var snapshot in snapshots)
        {
            cancellationToken.ThrowIfCancellationRequested();

            long sec = snapshot.TimestampMs / 1000;
            long usec = (snapshot.TimestampMs % 1000) * 1000;

            int packetLen = DummyEthernetHeader.Length + snapshot.PayloadSnapshot.Length;
            int origLen = DummyEthernetHeader.Length + snapshot.TotalLength;

            // Packet Header (16 bytes)
            writer.Write((uint)sec);
            writer.Write((uint)usec);
            writer.Write((uint)packetLen);
            writer.Write((uint)origLen);

            // Packet Data
            writer.Write(DummyEthernetHeader);
            writer.Write(snapshot.PayloadSnapshot);
        }

        await outputStream.FlushAsync(cancellationToken);
    }

    public static async Task ExportToCsvAsync(IEnumerable<CapturedPacketSnapshot> snapshots, Stream outputStream, CancellationToken cancellationToken = default)
    {
        using var writer = new StreamWriter(outputStream, Encoding.UTF8, leaveOpen: true);

        await writer.WriteLineAsync("Index,TimestampMs,Direction,Source,Destination,Protocol,Length,Summary,CrapNetEffect,Rule");

        foreach (var snapshot in snapshots)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var line = $"{snapshot.SequenceNumber},{snapshot.TimestampMs},{snapshot.Descriptor.Direction}," +
                       $"\"{snapshot.Descriptor.SourceAddress}:{snapshot.Descriptor.SourcePort}\"," +
                       $"\"{snapshot.Descriptor.DestinationAddress}:{snapshot.Descriptor.DestinationPort}\"," +
                       $"\"{snapshot.Descriptor.Protocol}\",{snapshot.TotalLength}," +
                       $"\"{EscapeCsv(snapshot.ProtocolSummary)}\",\"{EscapeCsv(snapshot.EffectBadge)}\"," +
                       $"\"{EscapeCsv(snapshot.RuleName)}\"";

            await writer.WriteLineAsync(line.AsMemory(), cancellationToken);
        }

        await writer.FlushAsync(cancellationToken);
    }

    private static string EscapeCsv(string text) => text.Replace("\"", "\"\"");
}
