using System.Collections.Immutable;

namespace RecDiffy;

internal sealed record DecimalColumn(string Name, ImmutableArray<decimal> Values, ImmutableArray<bool> Nulls) : Column(Name, FieldType.Decimal);
