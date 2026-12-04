using RecDiffy.Results;

namespace RecDiffy;

internal sealed record MatchCounters(int IndexBuilds = 0, int SubsetSearches = 0, int DirtyResearches = 0, int Components = 0)
{
    public MatchCounters Built() => this with { IndexBuilds = IndexBuilds + 1 };

    public MatchCounters SawComponent() => this with { Components = Components + 1 };

    public MatchCounters SawSearch(bool dirty) => this with
    {
        SubsetSearches = SubsetSearches + 1,
        DirtyResearches = DirtyResearches + (dirty ? 1 : 0),
    };
}
