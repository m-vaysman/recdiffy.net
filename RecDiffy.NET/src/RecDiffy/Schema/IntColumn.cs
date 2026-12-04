using System.Collections.Immutable;

namespace RecDiffy;

internal sealed record IntColumn(string Name, FieldType Type, ImmutableArray<int> Values, ImmutableArray<bool> Nulls) : Column(Name, Type);
