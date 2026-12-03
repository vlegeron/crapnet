using Crapnet.App.ViewModels;
using Crapnet.App.Views;
using Crapnet.Application.Abstractions;
using Crapnet.Application.Engine;
using Crapnet.Application.UseCases;
using Crapnet.Infrastructure.Capture;
using Crapnet.Infrastructure.Hotspot;
using Crapnet.Infrastructure.Network;
using Crapnet.Infrastructure.Sharing;
using Crapnet.Infrastructure.Storage;
using Crapnet.Infrastructure.SystemServices;
using Microsoft.Extensions.DependencyInjection;

namespace Crapnet.App.Composition;

public static class CompositionRoot
{
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IRandomSource, DefaultRandomSource>();
        services.AddSingleton<IPrivilegeProbe, WindowsPrivilegeProbe>();
        services.AddSingleton<ICaptureDriverProbe, WinDivertDriverProbe>();

        services.AddSingleton<IPacketGateway, WinDivertPacketGateway>();
        services.AddSingleton<IHotspotController, WindowsHotspotController>();
        services.AddSingleton<IInternetSharingController, IcsSharingController>();
        services.AddSingleton<INetworkAdapterProvider, SystemNetworkAdapterProvider>();
        services.AddSingleton<IProfileStore, JsonProfileStore>();

        services.AddSingleton<IImpairmentEngine, ImpairmentEngine>();
        services.AddSingleton<ISessionOrchestrator, SessionOrchestrator>();

        services.AddSingleton<TrafficInspectorViewModel>();
        services.AddSingleton<ChoreographerViewModel>();

        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }
}
