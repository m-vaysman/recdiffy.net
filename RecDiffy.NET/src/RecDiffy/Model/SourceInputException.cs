namespace RecDiffy;

/// <summary>One reason an input cannot be run against a profile. Unlike a <see cref="ProfileError"/>, the profile is sound: the input is not.</summary>
public sealed record InputError(string Code, string Message);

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
