using Crapnet.Domain.Networking;
using Crapnet.Domain.Rules;

namespace Crapnet.Domain.Choreographer;

public sealed record ChoreographerSequence
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "New Sequence";
    public string Description { get; init; } = string.Empty;

    public MatchCriteria TriggerCondition { get; init; } = MatchCriteria.Any;
    public L7Protocol TriggerL7Protocol { get; init; } = L7Protocol.None;

    public bool AutoTrigger { get; init; } = true;
    public bool LoopOnCompletion { get; init; }

    public IReadOnlyList<ChoreographerStep> Steps { get; init; } = Array.Empty<ChoreographerStep>();

    public static ChoreographerSequence DefaultSample() => new()
    {
        Name = "Sample: Drop Packet #2 & Reset TCP",
        Description = "Pass 1st packet, drop 2nd packet, then reset next TCP packet",
        AutoTrigger = true,
        TriggerCondition = MatchCriteria.Any,
        Steps = new List<ChoreographerStep>
        {
            new() { StepNumber = 1, Name = "Pass initial packet", MatchCriteria = MatchCriteria.Any, RepeatCount = 1, Action = ChoreographerActionKind.Pass },
            new() { StepNumber = 2, Name = "Drop 2nd packet", MatchCriteria = MatchCriteria.Any, RepeatCount = 1, Action = ChoreographerActionKind.Drop },
            new() { StepNumber = 3, Name = "Reset next TCP packet", MatchCriteria = new MatchCriteria { Protocol = ProtocolFilter.Tcp }, RepeatCount = 1, Action = ChoreographerActionKind.Reset },
        }
    };

    public static ChoreographerSequence TlsInterruption() => new()
    {
        Name = "TLS Handshake Interruption",
        Description = "Pass 1st TLS packet, drop 2nd TLS packet, delay 3rd TLS packet by 500ms",
        AutoTrigger = true,
        TriggerL7Protocol = L7Protocol.Tls,
        Steps = new List<ChoreographerStep>
        {
            new() { StepNumber = 1, Name = "Pass ClientHello", L7ProtocolFilter = L7Protocol.Tls, Action = ChoreographerActionKind.Pass },
            new() { StepNumber = 2, Name = "Drop ServerHello", L7ProtocolFilter = L7Protocol.Tls, Action = ChoreographerActionKind.Drop },
            new() { StepNumber = 3, Name = "Delay next TLS record", L7ProtocolFilter = L7Protocol.Tls, Action = ChoreographerActionKind.Lag, DelayMs = 500 },
        }
    };

    public static ChoreographerSequence NtpInterruption() => new()
    {
        Name = "NTP Time Sync Interruption",
        Description = "Delay 1st NTP request by 1000ms, then drop 2nd NTP request",
        AutoTrigger = true,
        TriggerL7Protocol = L7Protocol.Ntp,
        Steps = new List<ChoreographerStep>
        {
            new() { StepNumber = 1, Name = "Lag initial NTP sync", L7ProtocolFilter = L7Protocol.Ntp, Action = ChoreographerActionKind.Lag, DelayMs = 1000 },
            new() { StepNumber = 2, Name = "Drop next NTP sync", L7ProtocolFilter = L7Protocol.Ntp, Action = ChoreographerActionKind.Drop },
        }
    };

    public static ChoreographerSequence AckDelayAndTamper() => new()
    {
        Name = "ACK Delay & Stream Corruption",
        Description = "Delay next 3 TCP ACK packets by 250ms, then tamper payload of 4th packet",
        AutoTrigger = true,
        TriggerCondition = new MatchCriteria { Protocol = ProtocolFilter.Tcp },
        Steps = new List<ChoreographerStep>
        {
            new() { StepNumber = 1, Name = "Delay 3 ACK packets", MatchCriteria = new MatchCriteria { Protocol = ProtocolFilter.Tcp }, Action = ChoreographerActionKind.Lag, DelayMs = 250, RepeatCount = 3 },
            new() { StepNumber = 2, Name = "Tamper next payload", MatchCriteria = new MatchCriteria { Protocol = ProtocolFilter.Tcp }, Action = ChoreographerActionKind.Tamper, TamperMaxBytes = 8, RepeatCount = 1 },
        }
    };

    public static ChoreographerSequence TcpRefusal() => new()
    {
        Name = "TCP Connection Refusal",
        Description = "Inject TCP RST on the very next TCP packet",
        AutoTrigger = true,
        TriggerCondition = new MatchCriteria { Protocol = ProtocolFilter.Tcp },
        Steps = new List<ChoreographerStep>
        {
            new() { StepNumber = 1, Name = "Reset TCP Connection", MatchCriteria = new MatchCriteria { Protocol = ProtocolFilter.Tcp }, Action = ChoreographerActionKind.Reset, RepeatCount = 1 },
        }
    };

    public static IReadOnlyList<ChoreographerSequence> BuiltInPresets { get; } = [
        DefaultSample(),
        TlsInterruption(),
        NtpInterruption(),
        AckDelayAndTamper(),
        TcpRefusal()
    ];
}
