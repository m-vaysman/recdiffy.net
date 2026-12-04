using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record ConsolidatedRow(
    IReadOnlyList<SourceRef> Members,
    RowContext Context,
    bool Quarantined,
    SuppressionReason? Suppression,
    string? Code,
    bool Packaged = false,
    bool LifecycleCollapsed = false,
    IReadOnlyList<SourceRef>? Lineage = null,
    IReadOnlyDictionary<SourceRef, ImmutableList<Diagnostic>>? MemberDiagnostics = null);
