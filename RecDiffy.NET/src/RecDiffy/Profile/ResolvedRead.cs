using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// The read contract of a format version 2 profile: what every condition, every rule argument and every attribution names,
// decided once at compile. A name stands for one source column or one declared field, never for one and then the other.
// Nothing at run time resolves a name again: it reads what is recorded here.

// One read as the compiler decided it. Field is the declaration of the field read. It is null for a source column, and for
// a field name that the profile does not declare, which only an attribution input can be.
internal sealed record ResolvedRead(ReadSource Source, string Name, FieldDeclaration? Field)
{
    public ReadPlan Plan => new(Name, Source, Field?.Type, Field is { Type: FieldType.Decimal, Scale: var scale } ? scale : null);
}
