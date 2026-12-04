namespace RecDiffy;

/// <summary>Raised before any row is processed when an input does not have what its side's profile declares, such as a column listed in <c>sources.&lt;side&gt;.columns</c>.</summary>
public sealed class SourceInputException(IReadOnlyList<InputError> errors) : Exception(Format(errors))
{
    public IReadOnlyList<InputError> Errors { get; } = errors;

    private static string Format(IReadOnlyList<InputError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return string.Join("; ", errors.Select(error => $"{error.Code}: {error.Message}"));
    }
}
