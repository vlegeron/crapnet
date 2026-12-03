using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Crapnet.Application.Engine;
using Crapnet.Domain.Choreographer;

namespace Crapnet.App.ViewModels;

public sealed partial class ChoreographerViewModel : ObservableObject, IDisposable
{
    private readonly IImpairmentEngine _engine;
    private readonly DispatcherTimer _statusTimer;
    private bool _disposed;

    [ObservableProperty]
    private ChoreographerSequence? _selectedPreset;

    [ObservableProperty]
    private string _sequenceName = "Sample Impairment Sequence";

    [ObservableProperty]
    private string _sequenceDescription = "Executes step-by-step impairments on matching traffic";

    [ObservableProperty]
    private bool _autoTrigger = true;

    [ObservableProperty]
    private bool _loopOnCompletion;

    [ObservableProperty]
    private SequenceState _currentState = SequenceState.Disarmed;

    [ObservableProperty]
    private int _currentStepIndex;

    [ObservableProperty]
    private int _currentStepMatchCount;

    [ObservableProperty]
    private string _statusText = "Sequence disarmed";

    public ObservableCollection<ChoreographerSequence> Presets { get; } = [];
    public ObservableCollection<ChoreographerStepViewModel> Steps { get; } = [];

    [ObservableProperty]
    private ChoreographerStepViewModel? _selectedStep;

    public ChoreographerViewModel(IImpairmentEngine engine)
    {
        _engine = engine;

        foreach (var preset in ChoreographerSequence.BuiltInPresets) Presets.Add(preset);

        var sample = ChoreographerSequence.DefaultSample();
        LoadSequence(sample);

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _statusTimer.Tick += (_, _) => UpdateStatus();
        _statusTimer.Start();
    }

    partial void OnSelectedPresetChanged(ChoreographerSequence? value)
    {
        if (value is not null)
        {
            LoadSequence(value);
        }
    }

    private void LoadSequence(ChoreographerSequence sequence)
    {
        SequenceName = sequence.Name;
        SequenceDescription = sequence.Description;
        AutoTrigger = sequence.AutoTrigger;
        LoopOnCompletion = sequence.LoopOnCompletion;

        Steps.Clear();
        foreach (var step in sequence.Steps) Steps.Add(new ChoreographerStepViewModel(step));

        SelectedStep = Steps.FirstOrDefault();
    }

    private void UpdateStatus()
    {
        CurrentState = _engine.Choreographer.State;
        CurrentStepIndex = _engine.Choreographer.CurrentStepIndex;
        CurrentStepMatchCount = _engine.Choreographer.CurrentStepMatchCount;

        StatusText = CurrentState switch
        {
            SequenceState.Disarmed => "Disarmed (Idle)",
            SequenceState.WaitingForTrigger => "Armed — Waiting for Trigger Event...",
            SequenceState.Active => $"Active — Executing Step #{CurrentStepIndex + 1} ({CurrentStepMatchCount} matched)",
            SequenceState.Completed => "Sequence Completed",
            SequenceState.TimedOut => "Step Timed Out",
            _ => CurrentState.ToString(),
        };
    }

    [RelayCommand]
    private void ArmSequence()
    {
        var seq = new ChoreographerSequence
        {
            Name = SequenceName,
            Description = SequenceDescription,
            AutoTrigger = AutoTrigger,
            LoopOnCompletion = LoopOnCompletion,
            Steps = Steps.Select(vm => vm.ToStep()).ToList(),
        };

        _engine.Choreographer.Arm(seq, startImmediately: !AutoTrigger);
        UpdateStatus();
    }

    [RelayCommand]
    private void DisarmSequence()
    {
        _engine.Choreographer.Disarm();
        UpdateStatus();
    }

    [RelayCommand]
    private void AddStep()
    {
        int nextNum = Steps.Count + 1;
        var vm = new ChoreographerStepViewModel
        {
            StepNumber = nextNum,
            Name = $"Step {nextNum}",
            Action = ChoreographerActionKind.Drop,
            RepeatCount = 1,
        };
        Steps.Add(vm);
        SelectedStep = vm;
    }

    [RelayCommand]
    private void RemoveStep()
    {
        if (SelectedStep is not null)
        {
            int index = Steps.IndexOf(SelectedStep);
            Steps.Remove(SelectedStep);
            ReindexSteps();
            SelectedStep = Steps.Count == 0 ? null : Steps[Math.Clamp(index, 0, Steps.Count - 1)];
        }
    }

    [RelayCommand]
    private void MoveStepUp() => MoveStep(-1);

    [RelayCommand]
    private void MoveStepDown() => MoveStep(1);

    private void MoveStep(int offset)
    {
        if (SelectedStep is not { } step) return;
        int index = Steps.IndexOf(step);
        int target = index + offset;
        if (index < 0 || target < 0 || target >= Steps.Count) return;

        Steps.Move(index, target);
        ReindexSteps();
    }

    private void ReindexSteps()
    {
        for (int i = 0; i < Steps.Count; i++)
        {
            Steps[i].StepNumber = i + 1;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _statusTimer.Stop();
    }
}
