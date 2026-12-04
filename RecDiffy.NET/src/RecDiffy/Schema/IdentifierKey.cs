using System.Collections.Immutable;

namespace RecDiffy;

internal readonly record struct IdentifierKey(string Scheme, string Scope, string Value);
