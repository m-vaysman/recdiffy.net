using System.Collections.Immutable;

namespace RecDiffy;

internal sealed record DateColumn(string Name, ImmutableArray<DateOnly> Values, ImmutableArray<bool> Nulls) : Column(Name, FieldType.Date);
