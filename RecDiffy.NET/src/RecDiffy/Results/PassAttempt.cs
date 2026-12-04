using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public sealed record PassAttempt(string PassId, PassVerdict Verdict, string? Key, ImmutableArray<SourceRef> Candidates, string? Detail);
