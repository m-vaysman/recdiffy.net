using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace RecDiffy.ThirteenF;

internal sealed class SecThrottle(TimeProvider timeProvider, TimeSpan minInterval)
{
    public static readonly SecThrottle ProcessDefault = new(TimeProvider.System, TimeSpan.FromMilliseconds(125));

    private readonly Lock _gate = new();
    private DateTimeOffset _nextSlotUtc = DateTimeOffset.MinValue;

    public ValueTask WaitTurnAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        TimeSpan delay;
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            var slot = now >= _nextSlotUtc ? now : _nextSlotUtc;
            _nextSlotUtc = slot + minInterval;
            delay = slot - now;
        }

        return delay > TimeSpan.Zero
            ? new ValueTask(Task.Delay(delay, timeProvider, ct))
            : ValueTask.CompletedTask;
    }
}
