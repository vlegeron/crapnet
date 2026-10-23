using Crapnet.Application.Choreographer;
using Crapnet.Domain.Choreographer;
using Crapnet.Domain.Networking;
using Crapnet.Domain.Rules;
using Xunit;

namespace Crapnet.Application.Tests;

public class ChoreographerTests
{
    [Fact]
    public void ChoreographerExecutesStepByStep()
    {
        var evaluator = new ChoreographerEvaluator();
        var sequence = new ChoreographerSequence
        {
            Name = "Test Sequence",
            AutoTrigger = true,
            Steps = new List<ChoreographerStep>
            {
                new() { StepNumber = 1, MatchCriteria = MatchCriteria.Any, RepeatCount = 1, Action = ChoreographerActionKind.Pass },
                new() { StepNumber = 2, MatchCriteria = MatchCriteria.Any, RepeatCount = 1, Action = ChoreographerActionKind.Drop },
                new() { StepNumber = 3, MatchCriteria = new MatchCriteria { Protocol = ProtocolFilter.Tcp }, RepeatCount = 1, Action = ChoreographerActionKind.Reset }
            }
        };

        evaluator.Arm(sequence, startImmediately: true);

        var descriptorTcp = new PacketDescriptor(LinkDirection.Uplink, TransportProtocol.Tcp, Ipv4Address.Parse("192.168.137.42"), 50000, Ipv4Address.Parse("8.8.8.8"), 443, 100, TcpFlags.Syn);
        var protoInfo = ParsedProtocolInfo.None;
        var random = ScriptedRandom.Always();

        // Packet 1 -> Pass
        var plan1 = evaluator.Evaluate(descriptorTcp, protoInfo, 1000, random);
        Assert.NotNull(plan1);
        Assert.Equal(Impairments.PacketAction.Forward, plan1.Value.Action);

        // Packet 2 -> Drop
        var plan2 = evaluator.Evaluate(descriptorTcp, protoInfo, 1010, random);
        Assert.NotNull(plan2);
        Assert.Equal(Impairments.PacketAction.Discard, plan2.Value.Action);

        // Packet 3 -> Reset
        var plan3 = evaluator.Evaluate(descriptorTcp, protoInfo, 1020, random);
        Assert.NotNull(plan3);
        Assert.Equal(Impairments.PacketAction.Reset, plan3.Value.Action);

        // Sequence finished -> Completed
        Assert.Equal(SequenceState.Completed, evaluator.State);
    }
}
