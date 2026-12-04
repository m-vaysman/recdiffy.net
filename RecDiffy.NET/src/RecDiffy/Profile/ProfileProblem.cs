using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RecDiffy;

/// <summary>One reason a profile cannot be built. <see cref="Code"/> is stable; <see cref="Location"/> says where, for example <c>paths[trades].passes[P2].key[3]</c>.</summary>
public sealed record ProfileProblem(string Code, string Message, string Location);
