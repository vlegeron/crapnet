using Crapnet.Application.Abstractions;
using Crapnet.Application.Impairments;
using Crapnet.Domain.Choreographer;
using Crapnet.Domain.Networking;
using Crapnet.Domain.Rules;

namespace Crapnet.Application.Choreographer;

public sealed class ChoreographerEvaluator
{
    private readonly object _lock = new();

    private ChoreographerSequence? _activeSequence;
    private SequenceState _state = SequenceState.Disarmed;
    private int _currentStepIndex;
    private int _currentStepMatchCount;
    private long _stepStartTimeMs;

    public SequenceState State
    {
        get { lock (_lock) return _state; }
    }

    public int CurrentStepIndex
    {
        get { lock (_lock) return _currentStepIndex; }
    }

    public int CurrentStepMatchCount
    {
        get { lock (_lock) return _currentStepMatchCount; }
    }

    public ChoreographerSequence? ActiveSequence
    {
        get { lock (_lock) return _activeSequence; }
    }

    public void Arm(ChoreographerSequence sequence, bool startImmediately = false)
    {
        ArgumentNullException.ThrowIfNull(sequence);

        lock (_lock)
        {
            _activeSequence = sequence;
            _currentStepIndex = 0;
            _currentStepMatchCount = 0;
            _stepStartTimeMs = 0;

            if (startImmediately || !sequence.AutoTrigger)
            {
                _state = SequenceState.Active;
            }
            else
            {
                _state = SequenceState.WaitingForTrigger;
            }
        }
    }

    public void Disarm()
    {
        lock (_lock)
        {
            _state = SequenceState.Disarmed;
            _activeSequence = null;
            _currentStepIndex = 0;
            _currentStepMatchCount = 0;
        }
    }

    public PacketPlan? Evaluate(
        in PacketDescriptor descriptor,
        ParsedProtocolInfo protocolInfo,
        long nowMs,
        IRandomSource random)
    {
        lock (_lock)
        {
            if (_state is SequenceState.Disarmed or SequenceState.Completed or SequenceState.TimedOut)
                return null;

            if (_activeSequence is null || _activeSequence.Steps.Count == 0)
                return null;

            if (_state == SequenceState.WaitingForTrigger)
            {
                if (!MatchesCriteriaAndL7(_activeSequence.TriggerCondition, _activeSequence.TriggerL7Protocol, descriptor, protocolInfo))
                {
                    return null;
                }

                _state = SequenceState.Active;
                _currentStepIndex = 0;
                _currentStepMatchCount = 0;
                _stepStartTimeMs = nowMs;
            }

            if (_currentStepIndex >= _activeSequence.Steps.Count)
            {
                CompleteOrLoop(nowMs);
                return null;
            }

            var step = _activeSequence.Steps[_currentStepIndex];

            if (_stepStartTimeMs == 0) _stepStartTimeMs = nowMs;

            if (step.StepTimeoutSeconds > 0)
            {
                var elapsedSec = (nowMs - _stepStartTimeMs) / 1000;
                if (elapsedSec > step.StepTimeoutSeconds)
                {
                    AdvanceStep(nowMs);
                    if (_state != SequenceState.Active) return null;
                    step = _activeSequence.Steps[_currentStepIndex];
                }
            }

            if (!MatchesCriteriaAndL7(step.MatchCriteria, step.L7ProtocolFilter, descriptor, protocolInfo))
            {
                return null;
            }

            _currentStepMatchCount++;
            var syntheticRule = Rule.Create($"Sequence Step #{step.StepNumber}: {step.Name}") with
            {
                Match = step.MatchCriteria,
            };

            PacketPlan plan = step.Action switch
            {
                ChoreographerActionKind.Pass => PacketPlan.Forward(nowMs, syntheticRule),
                ChoreographerActionKind.Drop => PacketPlan.Discarded(DiscardReason.Dropped, syntheticRule),
                ChoreographerActionKind.Reset when descriptor.Protocol == TransportProtocol.Tcp => new PacketPlan
                {
                    Action = PacketAction.Reset,
                    ReleaseAtMilliseconds = nowMs,
                    Rule = syntheticRule,
                },
                ChoreographerActionKind.Lag => new PacketPlan
                {
                    Action = PacketAction.Forward,
                    ReleaseAtMilliseconds = nowMs + step.DelayMs,
                    Rule = syntheticRule,
                },
                ChoreographerActionKind.Tamper => new PacketPlan
                {
                    Action = PacketAction.Forward,
                    ReleaseAtMilliseconds = nowMs,
                    Tamper = true,
                    Rule = syntheticRule,
                },
                ChoreographerActionKind.Duplicate => new PacketPlan
                {
                    Action = PacketAction.Forward,
                    ReleaseAtMilliseconds = nowMs,
                    ExtraCopies = step.DuplicateCopies,
                    Rule = syntheticRule,
                },
                ChoreographerActionKind.Throttle => new PacketPlan
                {
                    Action = PacketAction.Forward,
                    ReleaseAtMilliseconds = nowMs + step.DelayMs,
                    Rule = syntheticRule,
                },
                _ => PacketPlan.Forward(nowMs, syntheticRule),
            };

            if (_currentStepMatchCount >= step.RepeatCount)
            {
                AdvanceStep(nowMs);
            }

            return plan;
        }
    }

    private void AdvanceStep(long nowMs)
    {
        _currentStepIndex++;
        _currentStepMatchCount = 0;
        _stepStartTimeMs = nowMs;

        if (_activeSequence is null || _currentStepIndex >= _activeSequence.Steps.Count)
        {
            CompleteOrLoop(nowMs);
        }
    }

    private void CompleteOrLoop(long nowMs)
    {
        if (_activeSequence?.LoopOnCompletion == true)
        {
            _currentStepIndex = 0;
            _currentStepMatchCount = 0;
            _stepStartTimeMs = nowMs;
            _state = _activeSequence.AutoTrigger ? SequenceState.WaitingForTrigger : SequenceState.Active;
        }
        else
        {
            _state = SequenceState.Completed;
        }
    }

    private static bool MatchesCriteriaAndL7(
        MatchCriteria criteria,
        L7Protocol l7Filter,
        in PacketDescriptor descriptor,
        ParsedProtocolInfo protocolInfo)
    {
        if (!criteria.Matches(descriptor)) return false;
        if (l7Filter != L7Protocol.None && protocolInfo.Protocol != l7Filter) return false;
        return true;
    }
}
