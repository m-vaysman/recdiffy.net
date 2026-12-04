using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public sealed record RowResult(
    SourceRef Row,
    Disposition Disposition,
    SuppressionReason? Suppression,
    InputValidity Validity,
    IReadOnlyList<Diagnostic> Diagnostics,
    GroupId? EntryId);
