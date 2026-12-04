using System.Collections.Immutable;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal interface IAttribution
{
    string Name { get; }

    ImmutableArray<string> Roots { get; }

    AttributionStage Stage { get; }

    bool Explains(RowContext left, RowContext right, FieldDeclaration field, decimal delta, MidpointMode midpoint);

    FieldOutcome Outcome(RootOutcomes roots);

    ImmutableArray<string> AttributedTo(RootOutcomes roots);
}
