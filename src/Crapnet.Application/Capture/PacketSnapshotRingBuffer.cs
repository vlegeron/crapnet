namespace Crapnet.Application.Capture;

public sealed class PacketSnapshotRingBuffer
{
    private readonly CapturedPacketSnapshot[] _buffer;
    private readonly object _lock = new();
    private int _head;
    private int _count;
    private long _sequenceCounter;

    public int Capacity { get; }

    public PacketSnapshotRingBuffer(int capacity = 10_000)
    {
        Capacity = capacity > 0 ? capacity : 10_000;
        _buffer = new CapturedPacketSnapshot[Capacity];
    }

    public long SequenceCounter => Interlocked.Read(ref _sequenceCounter);

    public void Push(CapturedPacketSnapshot snapshot)
    {
        lock (_lock)
        {
            _buffer[_head] = snapshot;
            _head = (_head + 1) % Capacity;
            if (_count < Capacity) _count++;
            Interlocked.Increment(ref _sequenceCounter);
        }
    }

    public List<CapturedPacketSnapshot> GetSnapshots(int maxCount = 10_000)
    {
        lock (_lock)
        {
            int returnCount = Math.Min(_count, maxCount);
            var result = new List<CapturedPacketSnapshot>(returnCount);

            int startIndex = (_head - _count + Capacity) % Capacity;
            if (_count > maxCount)
            {
                startIndex = (_head - returnCount + Capacity) % Capacity;
            }

            for (int i = 0; i < returnCount; i++)
            {
                int index = (startIndex + i) % Capacity;
                if (_buffer[index] is not null)
                {
                    result.Add(_buffer[index]);
                }
            }

            return result;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            Array.Clear(_buffer, 0, _buffer.Length);
            _head = 0;
            _count = 0;
        }
    }
}
