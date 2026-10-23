namespace Crapnet.Domain.Choreographer;

public enum SequenceState
{
    Disarmed = 0,
    WaitingForTrigger = 1,
    Active = 2,
    Completed = 3,
    TimedOut = 4,
}
