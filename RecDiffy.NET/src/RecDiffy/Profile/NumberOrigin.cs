using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>Where the number a rule writes comes from.</summary>
public enum NumberOrigin
{
    /// <summary>The rule reads the number from the source, changed at most by a conversion the rule declares to be exact, such as a factor or a sign. In format version 2 the row is refused (<c>DecimalBeyondScale</c>) when the result has a non-zero digit beyond the field's scale, and nothing is rounded away.</summary>
    Source,

    /// <summary>The rule computes the number from fields the row already holds, and rounds the result to the field's scale.</summary>
    Derived,
}
