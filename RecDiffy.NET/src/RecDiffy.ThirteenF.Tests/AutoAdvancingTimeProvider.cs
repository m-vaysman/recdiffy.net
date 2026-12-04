using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace RecDiffy.ThirteenF.Tests;

internal sealed class AutoAdvancingTimeProvider(DateTimeOffset initialUtc) : TimeProvider
{
    private readonly Lock _gate = new();
    private DateTimeOffset _now = initialUtc;
    private readonly List<TimeSpan> _delays = [];

    public IReadOnlyList<TimeSpan> RecordedDelays
    {
        get
        {
            lock (_gate)
            {
                return [.. _delays];
            }
        }
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime > TimeSpan.Zero)
        {
            lock (_gate)
            {
                _delays.Add(dueTime);
                _now += dueTime;
            }
        }

        if (dueTime != Timeout.InfiniteTimeSpan)
            callback(state);

        return NoOpTimer.Instance;
    }

    private sealed class NoOpTimer : ITimer
    {
        public static readonly NoOpTimer Instance = new();

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
