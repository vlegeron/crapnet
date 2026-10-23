using Crapnet.Application.Capture;

namespace Crapnet.Infrastructure.Export;

public static class PcapExporter
{
    public static Task ExportToPcapAsync(IEnumerable<CapturedPacketSnapshot> snapshots, Stream outputStream, CancellationToken cancellationToken = default)
        => Application.Export.PcapExporter.ExportToPcapAsync(snapshots, outputStream, cancellationToken);

    public static Task ExportToCsvAsync(IEnumerable<CapturedPacketSnapshot> snapshots, Stream outputStream, CancellationToken cancellationToken = default)
        => Application.Export.PcapExporter.ExportToCsvAsync(snapshots, outputStream, cancellationToken);
}
