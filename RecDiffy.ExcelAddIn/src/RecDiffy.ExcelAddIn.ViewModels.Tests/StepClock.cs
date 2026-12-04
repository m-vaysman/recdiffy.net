using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class StepClock(TimeSpan step) : TimeProvider
{
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

    private long _timestamp;

    public static StepClock QuarterSecond() => new(TimeSpan.FromMilliseconds(250));

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override long GetTimestamp()
    {
        var now = _timestamp;
        _timestamp += step.Ticks;
        return now;
    }

    public override DateTimeOffset GetUtcNow() => Now;
}
