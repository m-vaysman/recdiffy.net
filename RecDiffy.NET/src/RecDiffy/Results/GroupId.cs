using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public readonly record struct GroupId(string Value)
{
    public override string ToString() => Value;
}
