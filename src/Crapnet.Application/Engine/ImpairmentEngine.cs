using Crapnet.Application.Abstractions;
using Crapnet.Application.Capture;
using Crapnet.Application.Choreographer;
using Crapnet.Application.Impairments;
using Crapnet.Domain.Networking;
using Crapnet.Domain.Rules;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Crapnet.Application.Engine;

public sealed class ImpairmentEngine : IImpairmentEngine
{
    private readonly IPacketGateway _gateway;
    private readonly IClock _clock;
    private readonly IRandomSource _random;
    private readonly ILogger<ImpairmentEngine> _logger;
    private readonly ImpairmentPipeline _pipeline;
    private readonly RuleStateTable _states = new();
    private readonly object _lifecycle = new();

    private PacketScheduler? _scheduler;
    private CancellationTokenSource? _cancellation;
    private Thread? _captureThread;
    private EngineState _state = EngineState.Stopped;

    private Profile _activeProfile = Profile.Empty();
    private Profile? _pendingProfile;

    private long _packetsSeen;
    private long _packetsMatched;
    private long _packetsForwarded;
    private long _packetsDropped;
    private long _packetsDelayed;
    private long _packetsDuplicated;
    private long _packetsTampered;
    private long _packetsReset;
    private long _packetsReordered;
    private long _bytesUplink;
    private long _bytesDownlink;

    private long _startedAtMilliseconds;
    private long _lastSampleMilliseconds;
    private long _lastSampleUplinkBytes;
    private long _lastSampleDownlinkBytes;

    public PacketSnapshotRingBuffer InspectorRingBuffer { get; } = new(10_000);
    public ChoreographerEvaluator Choreographer { get; } = new();
    public SequenceTracker SequenceTracker { get; } = new();

    public ImpairmentEngine(
        IPacketGateway gateway,
        IClock clock,
        IRandomSource random,
        ILogger<ImpairmentEngine>? logger = null)
    {
        _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _logger = logger ?? NullLogger<ImpairmentEngine>.Instance;
        _pipeline = new ImpairmentPipeline(random);
    }

    public EngineState State
    {
        get { lock (_lifecycle) return _state; }
    }

    public bool Bypass { get; set; }

    public event EventHandler<EngineState>? StateChanged;
    public event EventHandler<string>? Faulted;

    public void Start(EngineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        lock (_lifecycle)
        {
            if (_state is EngineState.Running or EngineState.Starting) return;
            SetState(EngineState.Starting);
        }

        try
        {
            _activeProfile = options.Profile;
            _states.Clear();
            _states.Retain(options.Profile);
            ResetCounters();

            _gateway.Open(options.ToFilter());

            _scheduler = new PacketScheduler(_clock, Emit, _gateway.Release);
            _scheduler.Start();

            _cancellation = new CancellationTokenSource();
            _captureThread = new Thread(() => CaptureLoop(_cancellation.Token))
            {
                IsBackground = true,
                Name = "crapnet-capture",
                Priority = ThreadPriority.AboveNormal,
            };
            _captureThread.Start();

            _startedAtMilliseconds = _clock.ElapsedMilliseconds;
            _lastSampleMilliseconds = _startedAtMilliseconds;
            SetState(EngineState.Running);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not start the impairment engine.");
            SafeStop();
            SetState(EngineState.Faulted);
            Faulted?.Invoke(this, ex.Message);
            throw;
        }
    }

    public void Stop()
    {
        lock (_lifecycle)
        {
            if (_state is EngineState.Stopped or EngineState.Stopping) return;
            SetState(EngineState.Stopping);
        }

        SafeStop();
        SetState(EngineState.Stopped);
    }

    public void Apply(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (State == EngineState.Running) Volatile.Write(ref _pendingProfile, profile);
        else _activeProfile = profile;
    }

    public EngineStatistics Snapshot()
    {
        var now = _clock.ElapsedMilliseconds;
        var uplinkBytes = Interlocked.Read(ref _bytesUplink);
        var downlinkBytes = Interlocked.Read(ref _bytesDownlink);

        var elapsed = now - _lastSampleMilliseconds;
        double uplinkRate = 0, downlinkRate = 0;
        if (elapsed >= 50)
        {
            uplinkRate = (uplinkBytes - _lastSampleUplinkBytes) * 8_000d / elapsed;
            downlinkRate = (downlinkBytes - _lastSampleDownlinkBytes) * 8_000d / elapsed;

            _lastSampleMilliseconds = now;
            _lastSampleUplinkBytes = uplinkBytes;
            _lastSampleDownlinkBytes = downlinkBytes;
        }

        return new EngineStatistics
        {
            PacketsSeen = Interlocked.Read(ref _packetsSeen),
            PacketsMatched = Interlocked.Read(ref _packetsMatched),
            PacketsForwarded = Interlocked.Read(ref _packetsForwarded),
            PacketsDropped = Interlocked.Read(ref _packetsDropped),
            PacketsDelayed = Interlocked.Read(ref _packetsDelayed),
            PacketsDuplicated = Interlocked.Read(ref _packetsDuplicated),
            PacketsTampered = Interlocked.Read(ref _packetsTampered),
            PacketsReset = Interlocked.Read(ref _packetsReset),
            PacketsReordered = Interlocked.Read(ref _packetsReordered),
            BytesUplink = uplinkBytes,
            BytesDownlink = downlinkBytes,
            QueueDepth = _scheduler?.Count ?? 0,
            UplinkBitsPerSecond = Math.Max(0, uplinkRate),
            DownlinkBitsPerSecond = Math.Max(0, downlinkRate),
            Uptime = State == EngineState.Running
                ? TimeSpan.FromMilliseconds(now - _startedAtMilliseconds)
                : TimeSpan.Zero,
        };
    }

    private void CaptureLoop(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (!_gateway.TryReceive(out var packet, cancellationToken)) break;
                if (packet is null) continue;

                Process(packet);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The capture loop stopped unexpectedly.");
            SetState(EngineState.Faulted);
            Faulted?.Invoke(this, ex.Message);
        }
    }

    private void Process(CapturedPacket packet)
    {
        var now = _clock.ElapsedMilliseconds;
        var seqNum = Interlocked.Increment(ref _packetsSeen);

        if (packet.Descriptor.Direction == LinkDirection.Uplink)
            Interlocked.Add(ref _bytesUplink, packet.Length);
        else
            Interlocked.Add(ref _bytesDownlink, packet.Length);

        var protoInfo = L7ProtocolDetector.Detect(packet.PayloadSpan, packet.Descriptor);

        if (Bypass)
        {
            RecordSnapshot(packet, protoInfo, seqNum, now, "Passed", string.Empty);
            Emit(packet, 0);
            return;
        }

        var choreographerPlan = Choreographer.Evaluate(packet.Descriptor, protoInfo, now, _random);

        PacketPlan plan;
        if (choreographerPlan.HasValue)
        {
            plan = choreographerPlan.Value;
            if (plan.Rule is not null) Interlocked.Increment(ref _packetsMatched);
        }
        else
        {
            var pending = Interlocked.Exchange(ref _pendingProfile, null);
            if (pending is not null)
            {
                _activeProfile = pending;
                _states.Retain(pending);
            }

            plan = _pipeline.Evaluate(_activeProfile, _states, packet.Descriptor, packet.Length, now);
            if (plan.Rule is not null) Interlocked.Increment(ref _packetsMatched);
        }

        string effectBadge = plan.Action switch
        {
            PacketAction.Discard when plan.Discard == DiscardReason.Blocked => "Blocked",
            PacketAction.Discard => "Dropped",
            PacketAction.Reset => "Reset (TCP RST)",
            PacketAction.Forward when plan.Tamper => "Tampered",
            PacketAction.Forward when plan.ExtraCopies > 0 => $"Duplicated (x{plan.ExtraCopies + 1})",
            PacketAction.Forward when plan.IsDelayed(now) => $"Delayed (+{plan.ReleaseAtMilliseconds - now}ms)",
            _ => "Passed"
        };

        RecordSnapshot(packet, protoInfo, seqNum, now, effectBadge, plan.Rule?.Name ?? string.Empty);

        switch (plan.Action)
        {
            case PacketAction.Discard:
                Interlocked.Increment(ref _packetsDropped);
                _gateway.Release(packet);
                return;

            case PacketAction.Reset:
                EmitReset(packet);
                return;

            default:
                Forward(packet, plan, now);
                return;
        }
    }

    private void RecordSnapshot(CapturedPacket packet, ParsedProtocolInfo protoInfo, long seqNum, long nowMs, string effectBadge, string ruleName)
    {
        try
        {
            int snaplen = Math.Min(packet.Length, 2048);
            byte[] payloadCopy = new byte[snaplen];
            packet.Span[..snaplen].CopyTo(payloadCopy);

            var (ackedIdx, isReassembled) = SequenceTracker.Track(seqNum, packet.Descriptor, packet.PayloadLength);

            var snapshot = new CapturedPacketSnapshot
            {
                SequenceNumber = seqNum,
                Timestamp = _clock.UtcNow,
                TimestampMs = nowMs,
                Descriptor = packet.Descriptor,
                ProtocolInfo = protoInfo,
                PayloadSnapshot = payloadCopy,
                TotalLength = packet.Length,
                EffectBadge = effectBadge,
                RuleName = ruleName,
                AckedPacketIndex = ackedIdx,
                IsReassembledPduSegment = isReassembled,
            };

            InspectorRingBuffer.Push(snapshot);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not record packet snapshot.");
        }
    }

    private void Forward(CapturedPacket packet, in PacketPlan plan, long now)
    {
        if (plan.Tamper && plan.Rule is not null)
        {
            var changed = PacketMutator.Tamper(packet.PayloadSpan, plan.Rule.Impairments.Tamper.MaxBytes, _random);
            if (changed > 0)
            {
                Interlocked.Increment(ref _packetsTampered);
                if (!plan.LeaveChecksumBroken) _gateway.RecalculateChecksums(packet);
            }
        }

        if (plan.Reordered) Interlocked.Increment(ref _packetsReordered);

        if (!plan.IsDelayed(now))
        {
            Emit(packet, plan.ExtraCopies);
            return;
        }

        if (_scheduler?.TrySchedule(packet, plan.ReleaseAtMilliseconds, plan.ExtraCopies) == true)
        {
            Interlocked.Increment(ref _packetsDelayed);
            return;
        }

        Interlocked.Increment(ref _packetsDropped);
        _gateway.Release(packet);
    }

    private void EmitReset(CapturedPacket packet)
    {
        if (TcpResetWriter.TryRewriteAsReset(packet.Span, out var length))
        {
            packet.Length = length;
            _gateway.RecalculateChecksums(packet);
            Interlocked.Increment(ref _packetsReset);
        }

        Emit(packet, 0);
    }

    private void Emit(CapturedPacket packet, int extraCopies)
    {
        try
        {
            _gateway.Send(packet);
            Interlocked.Increment(ref _packetsForwarded);

            for (var i = 0; i < extraCopies; i++)
            {
                _gateway.Send(packet);
                Interlocked.Increment(ref _packetsDuplicated);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Dropping a packet that could not be reinjected.");
        }
        finally
        {
            _gateway.Release(packet);
        }
    }

    private void SafeStop()
    {
        try { _cancellation?.Cancel(); } catch (Exception ex) { _logger.LogDebug(ex, "Cancellation failed."); }
        try { _gateway.Close(); } catch (Exception ex) { _logger.LogDebug(ex, "Closing the gateway failed."); }

        _captureThread?.Join(TimeSpan.FromSeconds(2));
        _captureThread = null;

        _scheduler?.Stop();
        _scheduler?.Dispose();
        _scheduler = null;

        _cancellation?.Dispose();
        _cancellation = null;

        _states.Clear();
    }

    private void ResetCounters()
    {
        Interlocked.Exchange(ref _packetsSeen, 0);
        Interlocked.Exchange(ref _packetsMatched, 0);
        Interlocked.Exchange(ref _packetsForwarded, 0);
        Interlocked.Exchange(ref _packetsDropped, 0);
        Interlocked.Exchange(ref _packetsDelayed, 0);
        Interlocked.Exchange(ref _packetsDuplicated, 0);
        Interlocked.Exchange(ref _packetsTampered, 0);
        Interlocked.Exchange(ref _packetsReset, 0);
        Interlocked.Exchange(ref _packetsReordered, 0);
        Interlocked.Exchange(ref _bytesUplink, 0);
        Interlocked.Exchange(ref _bytesDownlink, 0);
        _lastSampleUplinkBytes = 0;
        _lastSampleDownlinkBytes = 0;
        InspectorRingBuffer.Clear();
        SequenceTracker.Clear();
    }

    private void SetState(EngineState state)
    {
        lock (_lifecycle)
        {
            if (_state == state) return;
            _state = state;
        }

        StateChanged?.Invoke(this, state);
    }

    public void Dispose()
    {
        Stop();
        _gateway.Dispose();
    }
}
