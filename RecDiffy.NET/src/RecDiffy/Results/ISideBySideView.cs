using System.Collections.Immutable;

namespace RecDiffy.Results;

public interface ISideBySideView
{
    ImmutableArray<SideBySideLine> Lines { get; }
}
