using CommunityToolkit.Mvvm.ComponentModel;
using Crapnet.Domain.Choreographer;
using Crapnet.Domain.Networking;
using Crapnet.Domain.Rules;

namespace Crapnet.App.ViewModels;

public sealed partial class ChoreographerStepViewModel : ObservableObject
{
    [ObservableProperty] private int _stepNumber = 1;
    [ObservableProperty] private string _name = "Step 1";
    [ObservableProperty] private ChoreographerActionKind _action = ChoreographerActionKind.Drop;
    [ObservableProperty] private int _repeatCount = 1;
    [ObservableProperty] private int _delayMs = 100;
    [ObservableProperty] private int _tamperMaxBytes = 4;
    [ObservableProperty] private int _duplicateCopies = 1;
    [ObservableProperty] private int _stepTimeoutSeconds = 30;

    [ObservableProperty] private DirectionFilter _direction = DirectionFilter.Both;
    [ObservableProperty] private ProtocolFilter _protocol = ProtocolFilter.Any;
    [ObservableProperty] private L7Protocol _l7ProtocolFilter = L7Protocol.None;
    [ObservableProperty] private string _remotePortText = string.Empty;

    public List<ChoreographerActionKind> ActionKinds { get; } = Enum.GetValues<ChoreographerActionKind>().ToList();
    public List<DirectionFilter> Directions { get; } = Enum.GetValues<DirectionFilter>().ToList();
    public List<ProtocolFilter> Protocols { get; } = Enum.GetValues<ProtocolFilter>().ToList();
    public List<L7Protocol> L7Protocols { get; } = Enum.GetValues<L7Protocol>().ToList();

    public ChoreographerStepViewModel() { }

    public ChoreographerStepViewModel(ChoreographerStep step)
    {
        StepNumber = step.StepNumber;
        Name = step.Name;
        Action = step.Action;
        RepeatCount = step.RepeatCount;
        DelayMs = step.DelayMs;
        TamperMaxBytes = step.TamperMaxBytes;
        DuplicateCopies = step.DuplicateCopies;
        StepTimeoutSeconds = step.StepTimeoutSeconds;
        Direction = step.MatchCriteria.Direction;
        Protocol = step.MatchCriteria.Protocol;
        L7ProtocolFilter = step.L7ProtocolFilter;
        RemotePortText = step.MatchCriteria.RemotePorts.MatchesAnything ? string.Empty : step.MatchCriteria.RemotePorts.ToString();
    }

    public string Summary => $"{Action} ({RepeatCount}x) Direction: {Direction}, Proto: {Protocol}{(L7ProtocolFilter != L7Protocol.None ? $", L7: {L7ProtocolFilter}" : "")}{(string.IsNullOrEmpty(RemotePortText) ? "" : $", Port: {RemotePortText}")}";

    public ChoreographerStep ToStep() => new()
    {
        StepNumber = StepNumber,
        Name = Name,
        Action = Action,
        RepeatCount = RepeatCount,
        DelayMs = DelayMs,
        TamperMaxBytes = TamperMaxBytes,
        DuplicateCopies = DuplicateCopies,
        StepTimeoutSeconds = StepTimeoutSeconds,
        L7ProtocolFilter = L7ProtocolFilter,
        MatchCriteria = new MatchCriteria
        {
            Direction = Direction,
            Protocol = Protocol,
            RemotePorts = PortSelector.TryParse(RemotePortText, out var portSel, out _) ? portSel : PortSelector.Any,
        }
    };
}
