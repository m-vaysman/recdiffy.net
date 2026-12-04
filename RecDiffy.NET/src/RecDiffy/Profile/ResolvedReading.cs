using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy;

internal sealed record ResolvedReading(CultureInfo Culture, CultureOrigin Origin, bool StrictDateFormats)
{
    public SideReading Stamp() =>
        new(Culture.Name, Culture.NumberFormat.NumberDecimalSeparator, Culture.NumberFormat.NumberGroupSeparator, Origin, StrictDateFormats);
}
