using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Rules;

public interface INormalizationRule
{
    string RuleId { get; }

    RulePhase Phase { get; }

    IReadOnlyList<FieldId> Reads { get; }

    IReadOnlyList<FieldId> Writes { get; }

    void Apply(ref RowContext row);
}
