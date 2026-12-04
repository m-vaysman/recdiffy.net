using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record ToleranceDeclaration(string Kind, decimal? Absolute, decimal? Relative, string? Attributed, WhenClause? When, int? Days = null);
