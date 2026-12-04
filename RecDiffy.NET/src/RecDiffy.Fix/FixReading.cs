namespace RecDiffy.Fix;

/// <summary>What reading one frame gave: an accepted message, or a rejection with its reason.</summary>
public abstract record FixReading(string Text);
