using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record DiffDeclaration(IReadOnlyDictionary<string, FieldDiffDeclaration> Fields);
