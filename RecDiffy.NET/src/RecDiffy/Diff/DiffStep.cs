using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record DiffStep(FieldDeclaration Field, ToleranceDeclaration? Tolerance, string? Attribution, IAttribution? Formula, WhenClause? ApplicableWhen, bool ByConstruction = false, bool NotCombined = false, string? Combine = null, bool ConserveTolerance = false)
{
    // Profile format version 2: ApplicableWhen and the tolerance's When as the run reads them, with their subject and operands fixed. Null when there is none, and in format version 1.
    public TypedWhen? ApplicableTyped { get; init; }

    public TypedWhen? ToleranceTyped { get; init; }

    // Format version 1: the attribution as it explained a difference before the read contract. Null when it did not change, and in format version 2.
    public IAttribution? FormatOne { get; init; }

    // What the attribution named for this field reads, as it declares. Null when it declares none, or there is no attribution.
    public AttributionInputs? Inputs { get; init; }

    // The inputs the profile does not declare as fields. They are not part of the reconciliation, and the attribution reads them as blank.
    public ImmutableArray<AttributionInput> Undeclared { get; init; } = [];
}
