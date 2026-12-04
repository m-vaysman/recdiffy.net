using System.Globalization;

namespace RecDiffy.Benchmarks;

// Issue #64. Each shape is a seeded input together with the outcome it was built to give.
public enum BenchShape
{
    ExactPairs,
    Unmatched,
    SmallAllocations,
    SplittableBlocks,
    OversizedComponents,
    DisjointTargets,
    WildcardHeavy,
    RepeatedIdentity,
}
