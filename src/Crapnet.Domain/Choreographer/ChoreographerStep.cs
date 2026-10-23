using Crapnet.Domain.Networking;
using Crapnet.Domain.Rules;

namespace Crapnet.Domain.Choreographer;

public sealed record ChoreographerStep
{
    public required int StepNumber { get; init; }
    public string Name { get; init; } = string.Empty;
    public MatchCriteria MatchCriteria { get; init; } = MatchCriteria.Any;
    public L7Protocol L7ProtocolFilter { get; init; } = L7Protocol.None;

    /// <summary>Number of matching packets this step applies to before advancing.</summary>
    public int RepeatCount { get; init; } = 1;

    public ChoreographerActionKind Action { get; init; } = ChoreographerActionKind.Pass;

    /// <summary>Delay in milliseconds when Action is Lag or Throttle.</summary>
    public int DelayMs { get; init; } = 100;

    /// <summary>Maximum bytes to corrupt when Action is Tamper.</summary>
    public int TamperMaxBytes { get; init; } = 4;

    /// <summary>Number of extra duplicate copies when Action is Duplicate.</summary>
    public int DuplicateCopies { get; init; } = 1;

    /// <summary>Timeout in seconds before step auto-advances or fails if no packet arrives.</summary>
    public int StepTimeoutSeconds { get; init; } = 30;

    public string Describe()
    {
        var criteria = MatchCriteria.Describe();
        var l7 = L7ProtocolFilter != L7Protocol.None ? $" [{L7ProtocolFilter}]" : "";
        var action = Action switch
        {
            ChoreographerActionKind.Pass => "Pass",
            ChoreographerActionKind.Drop => "Drop",
            ChoreographerActionKind.Lag => $"Lag {DelayMs}ms",
            ChoreographerActionKind.Reset => "Reset (TCP RST)",
            ChoreographerActionKind.Tamper => $"Tamper {TamperMaxBytes}B",
            ChoreographerActionKind.Duplicate => $"Duplicate x{DuplicateCopies}",
            ChoreographerActionKind.Throttle => $"Throttle {DelayMs}ms",
            _ => Action.ToString(),
        };

        return $"Step #{StepNumber}: {action} ({RepeatCount}x) on {criteria}{l7}";
    }
}
