using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

/// <summary>One side's declared reading: its culture name (empty for invariant) and whether its date formats are strict. Null means not declared.</summary>
public sealed record SourceReading(string? Culture, bool? StrictDateFormats);
