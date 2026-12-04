using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record CompiledRule(INormalizationRule Rule, WhenClause? When, RuleCall? Call = null)
{
    // Profile format version 2: the condition with its subject and operands fixed at compile. Null when the rule has none, and in format version 1.
    public TypedWhen? Typed { get; init; }

    public string? Source => Call?.Strings.GetValueOrDefault("from");
}
