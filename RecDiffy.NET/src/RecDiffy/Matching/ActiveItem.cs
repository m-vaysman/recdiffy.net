using System.Collections.Immutable;

namespace RecDiffy;

internal sealed record ActiveItem(int Index, Side Side, ConsolidatedRow Row);
