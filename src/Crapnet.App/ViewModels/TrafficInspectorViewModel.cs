using System.Collections.ObjectModel;
using System.Text;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Crapnet.Application.Capture;
using Crapnet.Application.Engine;
using Crapnet.Application.Export;

namespace Crapnet.App.ViewModels;

public sealed partial class TrafficInspectorViewModel : ObservableObject, IDisposable
{
    private readonly IImpairmentEngine _engine;
    private readonly DispatcherTimer _pollTimer;
    private readonly List<CapturedPacketSnapshot> _allSnapshots = [];
    private long _lastSequenceNumber;
    private bool _disposed;

    public ObservableCollection<CapturedPacketSnapshot> DisplayedPackets { get; } = [];

    [ObservableProperty]
    private CapturedPacketSnapshot? _selectedPacket;

    [ObservableProperty]
    private bool _isPaused;

    [ObservableProperty]
    private bool _isAutoScrollEnabled = true;

    [ObservableProperty]
    private string _selectedDirectionFilter = "All";

    [ObservableProperty]
    private string _selectedProtocolFilter = "All";

    [ObservableProperty]
    private string _selectedImpairmentFilter = "All";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Inspector ready";

    public List<string> DirectionFilters { get; } = ["All", "Uplink", "Downlink"];
    public List<string> ProtocolFilters { get; } = ["All", "TCP", "UDP", "ICMP", "DNS", "TLS", "HTTP", "WebSocket", "NTP"];
    public List<string> ImpairmentFilters { get; } = ["All", "Impaired Only", "Clean Only", "Dropped", "Delayed", "Reset", "Tampered", "Duplicated"];

    public TrafficInspectorViewModel(IImpairmentEngine engine)
    {
        _engine = engine;

        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _pollTimer.Tick += (_, _) => PollRingBuffer();
        _pollTimer.Start();
    }

    private void PollRingBuffer()
    {
        if (IsPaused || _disposed) return;

        var snapshots = _engine.InspectorRingBuffer.GetSnapshots(1000);
        if (snapshots.Count == 0) return;

        var newSnapshots = snapshots.Where(s => s.SequenceNumber > _lastSequenceNumber).ToList();
        if (newSnapshots.Count == 0) return;

        foreach (var item in newSnapshots)
        {
            _allSnapshots.Add(item);
            if (item.SequenceNumber > _lastSequenceNumber)
            {
                _lastSequenceNumber = item.SequenceNumber;
            }

            if (MatchesFilters(item))
            {
                DisplayedPackets.Add(item);
                if (DisplayedPackets.Count > 1000)
                {
                    DisplayedPackets.RemoveAt(0);
                }
            }
        }

        StatusMessage = $"Showing {DisplayedPackets.Count} packets (Total captured: {_engine.InspectorRingBuffer.SequenceCounter})";
    }

    partial void OnSelectedDirectionFilterChanged(string value)
    {
        if (string.IsNullOrEmpty(value)) SelectedDirectionFilter = "All";
        ReapplyFilters();
    }

    partial void OnSelectedProtocolFilterChanged(string value)
    {
        if (string.IsNullOrEmpty(value)) SelectedProtocolFilter = "All";
        ReapplyFilters();
    }

    partial void OnSelectedImpairmentFilterChanged(string value)
    {
        if (string.IsNullOrEmpty(value)) SelectedImpairmentFilter = "All";
        ReapplyFilters();
    }

    partial void OnSearchTextChanged(string value) => ReapplyFilters();

    private void ReapplyFilters()
    {
        var selected = SelectedPacket;
        DisplayedPackets.Clear();

        foreach (var item in _allSnapshots)
        {
            if (MatchesFilters(item))
            {
                DisplayedPackets.Add(item);
            }
        }

        if (selected is not null && DisplayedPackets.Contains(selected))
        {
            SelectedPacket = selected;
        }

        StatusMessage = $"Showing {DisplayedPackets.Count} packets";
    }

    private bool MatchesFilters(CapturedPacketSnapshot s)
    {
        var dirFilter = string.IsNullOrEmpty(SelectedDirectionFilter) ? "All" : SelectedDirectionFilter;
        var protoFilter = string.IsNullOrEmpty(SelectedProtocolFilter) ? "All" : SelectedProtocolFilter;
        var effectFilter = string.IsNullOrEmpty(SelectedImpairmentFilter) ? "All" : SelectedImpairmentFilter;

        if (!dirFilter.Equals("All", StringComparison.OrdinalIgnoreCase) && !s.Descriptor.Direction.ToString().Equals(dirFilter, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!protoFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (protoFilter.Equals("DNS", StringComparison.OrdinalIgnoreCase) && s.ProtocolInfo.Protocol != Domain.Networking.L7Protocol.Dns) return false;
            if (protoFilter.Equals("TLS", StringComparison.OrdinalIgnoreCase) && s.ProtocolInfo.Protocol != Domain.Networking.L7Protocol.Tls) return false;
            if (protoFilter.Equals("HTTP", StringComparison.OrdinalIgnoreCase) && s.ProtocolInfo.Protocol != Domain.Networking.L7Protocol.Http) return false;
            if (protoFilter.Equals("WebSocket", StringComparison.OrdinalIgnoreCase) && s.ProtocolInfo.Protocol != Domain.Networking.L7Protocol.WebSocket) return false;
            if (protoFilter.Equals("NTP", StringComparison.OrdinalIgnoreCase) && s.ProtocolInfo.Protocol != Domain.Networking.L7Protocol.Ntp) return false;
            if (protoFilter is "TCP" or "UDP" or "ICMP" && !s.Descriptor.Protocol.ToString().Equals(protoFilter, StringComparison.OrdinalIgnoreCase)) return false;
        }

        if (!effectFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (effectFilter.Equals("Impaired Only", StringComparison.OrdinalIgnoreCase) && s.EffectBadge == "Passed") return false;
            if (effectFilter.Equals("Clean Only", StringComparison.OrdinalIgnoreCase) && s.EffectBadge != "Passed") return false;
            if (effectFilter is "Dropped" or "Delayed" or "Reset" or "Tampered" or "Duplicated" && !s.EffectBadge.StartsWith(effectFilter, StringComparison.OrdinalIgnoreCase)) return false;
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var query = SearchText.Trim();
            bool match = s.ProtocolSummary.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || s.Descriptor.SourceAddress.ToString().Contains(query)
                        || s.Descriptor.DestinationAddress.ToString().Contains(query)
                        || s.EffectBadge.Contains(query, StringComparison.OrdinalIgnoreCase);

            if (!match) return false;
        }

        return true;
    }

    [RelayCommand]
    private void TogglePause() => IsPaused = !IsPaused;

    [RelayCommand]
    private void ToggleAutoScroll() => IsAutoScrollEnabled = !IsAutoScrollEnabled;

    [RelayCommand]
    private void Clear()
    {
        _lastSequenceNumber = Math.Max(_lastSequenceNumber, _engine.InspectorRingBuffer.SequenceCounter);
        _engine.InspectorRingBuffer.Clear();
        _allSnapshots.Clear();
        DisplayedPackets.Clear();
        SelectedPacket = null;
        StatusMessage = "Log cleared";
    }

    public async Task ExportPcapAsync(string filePath)
    {
        var snapshots = _allSnapshots.Count > 0 ? _allSnapshots : _engine.InspectorRingBuffer.GetSnapshots(10_000);
        using var stream = File.Create(filePath);
        await PcapExporter.ExportToPcapAsync(snapshots, stream);
        StatusMessage = $"Exported {snapshots.Count} packets to {Path.GetFileName(filePath)}";
    }

    public async Task ExportCsvAsync(string filePath)
    {
        var snapshots = _allSnapshots.Count > 0 ? _allSnapshots : _engine.InspectorRingBuffer.GetSnapshots(10_000);
        using var stream = File.Create(filePath);
        await PcapExporter.ExportToCsvAsync(snapshots, stream);
        StatusMessage = $"Exported {snapshots.Count} packets to {Path.GetFileName(filePath)}";
    }

    public string FormatHex(byte[] payload)
    {
        if (payload is null || payload.Length == 0) return "No payload";
        var sb = new StringBuilder(payload.Length * 4);
        for (int i = 0; i < payload.Length; i++)
        {
            if (i > 0 && i % 16 == 0) sb.AppendLine();
            sb.Append($"{payload[i]:X2} ");
        }
        return sb.ToString();
    }

    public string FormatAscii(byte[] payload)
    {
        if (payload is null || payload.Length == 0) return string.Empty;
        var sb = new StringBuilder(payload.Length);
        foreach (byte b in payload)
        {
            sb.Append(b >= 32 && b <= 126 ? (char)b : '.');
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pollTimer.Stop();
    }
}
