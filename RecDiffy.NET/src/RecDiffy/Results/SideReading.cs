namespace RecDiffy.Results;

/// <summary>How one side's text was read: the culture's name (empty for invariant), its separators, where the culture came from, and whether date formats were strict.</summary>
public sealed record SideReading(string Culture, string DecimalSeparator, string GroupSeparator, CultureOrigin Origin, bool StrictDateFormats);
