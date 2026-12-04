using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

internal readonly struct DateComparer : IFieldComparer<DateOnly>
{
    public FieldOutcome Compare(in DateOnly left, in DateOnly right, out Delta delta)
    {
        var days = right.DayNumber - left.DayNumber;
        delta = new Delta(days == 0 ? DeltaKind.None : DeltaKind.Days, 0m, days);
        return days == 0 ? FieldOutcome.Exact : FieldOutcome.Break;
    }
}
