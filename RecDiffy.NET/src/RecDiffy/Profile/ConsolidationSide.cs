using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

internal sealed record ConsolidationSide(LifecyclePlan? Lifecycle, IReadOnlyList<PackagePlan> Packages);
