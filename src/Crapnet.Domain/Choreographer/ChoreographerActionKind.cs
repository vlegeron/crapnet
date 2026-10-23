namespace Crapnet.Domain.Choreographer;

public enum ChoreographerActionKind
{
    Pass = 0,
    Drop = 1,
    Lag = 2,
    Reset = 3,
    Tamper = 4,
    Duplicate = 5,
    Throttle = 6,
}
