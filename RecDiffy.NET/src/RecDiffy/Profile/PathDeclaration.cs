using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record PathDeclaration(string Id, RouteDeclaration Route, IReadOnlyList<PassDeclaration> Passes, DiffDeclaration? Diff);
