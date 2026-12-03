using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Crapnet.App.ViewModels;

namespace Crapnet.App.Views;

public partial class TrafficInspectorView : UserControl
{
    public TrafficInspectorView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is TrafficInspectorViewModel vm)
        {
            vm.DisplayedPackets.CollectionChanged += (s, ev) =>
            {
                if (vm.IsAutoScrollEnabled && (ev.Action == NotifyCollectionChangedAction.Add || ev.Action == NotifyCollectionChangedAction.Reset))
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (TrafficDataGrid is null || vm.DisplayedPackets.Count == 0) return;
                        var lastItem = vm.DisplayedPackets[^1];
                        TrafficDataGrid.ScrollIntoView(lastItem, null);
                    }, DispatcherPriority.Background);
                }
            };
        }
    }

    private async void OnExportPcapClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not TrafficInspectorViewModel vm) return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export PCAP File",
            DefaultExtension = "pcap",
            SuggestedFileName = $"crapnet_capture_{DateTime.Now:yyyyMMdd_HHmmss}.pcap",
            FileTypeChoices = [new FilePickerFileType("PCAP File") { Patterns = ["*.pcap"] }]
        });

        if (file is not null)
        {
            await vm.ExportPcapAsync(file.Path.LocalPath);
        }
    }

    private async void OnExportCsvClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not TrafficInspectorViewModel vm) return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export CSV File",
            DefaultExtension = "csv",
            SuggestedFileName = $"crapnet_capture_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            FileTypeChoices = [new FilePickerFileType("CSV File") { Patterns = ["*.csv"] }]
        });

        if (file is not null)
        {
            await vm.ExportCsvAsync(file.Path.LocalPath);
        }
    }
}
