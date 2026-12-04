namespace RecDiffy.Fix;

/// <summary>A message that was read but makes no row, and why.</summary>
public sealed record FixSkipped(FixMessage Message, string Reason);
