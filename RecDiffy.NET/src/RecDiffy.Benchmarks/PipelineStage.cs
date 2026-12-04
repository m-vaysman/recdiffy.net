using BenchmarkDotNet.Attributes;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy.Benchmarks;

public enum PipelineStage
{
    Normalize,
    Consolidate,
    Packages,
    Match,
    Diff,
    Build,
}
