using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record IntakeRow(IReadOnlyList<SourceRef> Members, RowContext Context, bool Quarantined);
