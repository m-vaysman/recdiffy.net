using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>
/// Something in the profile text that the reader accepted but did not use, or used differently from what was written.
/// A diagnostic is information only: the profile compiles, and hashes, exactly as it did before the reader reported it.
/// </summary>
/// <param name="Code">One of <see cref="ProfileDiagnosticCodes"/>.</param>
/// <param name="Path">Where in the profile text, for example <c>paths[0].diff.fields.Price.tolerence</c>.</param>
/// <param name="Message">What the reader did with it.</param>
public sealed record ProfileDiagnostic(string Code, string Path, string Message);
