using Crapnet.Domain.Networking;

namespace Crapnet.Application.Capture;

public sealed class SequenceTracker
{
    private readonly record struct FlowKey(Ipv4Address SrcIp, ushort SrcPort, Ipv4Address DstIp, ushort DstPort);
    private readonly record struct FlowPacketInfo(long PacketIndex, uint SeqNumber, int PayloadLength);

    private readonly Dictionary<FlowKey, List<FlowPacketInfo>> _flowHistory = new();
    private readonly object _lock = new();

    public (long? AckedPacketIndex, bool IsReassembledPduSegment) Track(
        long packetIndex,
        in PacketDescriptor descriptor,
        int payloadLength)
    {
        if (descriptor.Protocol != TransportProtocol.Tcp)
            return (null, false);

        lock (_lock)
        {
            var forwardKey = new FlowKey(descriptor.SourceAddress, descriptor.SourcePort, descriptor.DestinationAddress, descriptor.DestinationPort);
            var reverseKey = new FlowKey(descriptor.DestinationAddress, descriptor.DestinationPort, descriptor.SourceAddress, descriptor.SourcePort);

            long? ackedPacketIndex = null;
            bool isReassembledPduSegment = false;

            if (descriptor.TcpFlags.HasFlag(TcpFlags.Ack) && descriptor.AckNumber > 0)
            {
                if (_flowHistory.TryGetValue(reverseKey, out var reversePackets))
                {
                    for (int i = reversePackets.Count - 1; i >= 0; i--)
                    {
                        var prev = reversePackets[i];
                        uint prevEnd = prev.SeqNumber + (uint)Math.Max(1, prev.PayloadLength);
                        if (descriptor.AckNumber >= prev.SeqNumber && descriptor.AckNumber <= prevEnd)
                        {
                            ackedPacketIndex = prev.PacketIndex;
                            break;
                        }
                    }
                }
            }

            if (payloadLength > 0)
            {
                if (_flowHistory.TryGetValue(forwardKey, out var forwardPackets) && forwardPackets.Count > 0)
                {
                    var lastForward = forwardPackets[^1];
                    uint expectedSeq = lastForward.SeqNumber + (uint)lastForward.PayloadLength;
                    if (descriptor.SequenceNumber == expectedSeq && lastForward.PayloadLength > 0)
                    {
                        isReassembledPduSegment = true;
                    }
                }
            }

            if (!_flowHistory.TryGetValue(forwardKey, out var flowPackets))
            {
                flowPackets = new List<FlowPacketInfo>(16);
                _flowHistory[forwardKey] = flowPackets;
            }

            flowPackets.Add(new FlowPacketInfo(packetIndex, descriptor.SequenceNumber, payloadLength));
            if (flowPackets.Count > 100) flowPackets.RemoveAt(0);

            if (_flowHistory.Count > 2000) _flowHistory.Clear();

            return (ackedPacketIndex, isReassembledPduSegment);
        }
    }

    public void Clear()
    {
        lock (_lock) _flowHistory.Clear();
    }
}
