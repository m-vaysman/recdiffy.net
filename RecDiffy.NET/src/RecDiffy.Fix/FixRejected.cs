namespace RecDiffy.Fix;

public sealed record FixRejected(string Text, string Reason) : FixReading(Text);
