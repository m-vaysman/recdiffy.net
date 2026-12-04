using System.Collections.Immutable;

namespace RecDiffy.Results;

internal sealed class SideBySideView(ImmutableArray<SideBySideLine> lines) : ISideBySideView
{
    public ImmutableArray<SideBySideLine> Lines { get; } = lines;
}
