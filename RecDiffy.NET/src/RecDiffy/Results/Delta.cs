using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public readonly record struct Delta(DeltaKind Kind, decimal Number, int Days);
