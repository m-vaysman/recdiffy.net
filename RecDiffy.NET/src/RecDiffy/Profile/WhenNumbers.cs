using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

/// <summary>The operands of a <see cref="WhenClause"/> that the profile wrote as JSON numbers, as the decimals they are. A null entry is an operand that is text, or that the clause does not have. <see cref="In"/> is in the order of the clause's in list.</summary>
public sealed record WhenNumbers(decimal? EqualsValue, decimal? NotEquals, IReadOnlyList<decimal?>? In);
