using System.Collections.Immutable;

namespace RecDiffy;

internal sealed record TextColumn(string Name, ImmutableArray<string?> Values, ImmutableArray<bool> Nulls) : Column(Name, FieldType.Text);
