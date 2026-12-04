using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record LifecyclePlan(string ActionField, string TargetField, string ScopeField, string CorrPointsAt);
