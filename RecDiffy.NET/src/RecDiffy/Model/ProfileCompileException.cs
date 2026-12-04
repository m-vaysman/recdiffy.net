namespace RecDiffy;

public sealed class ProfileCompileException(IReadOnlyList<ProfileError> errors) : Exception(Format(errors))
{
    public IReadOnlyList<ProfileError> Errors { get; } = errors;

    private static string Format(IReadOnlyList<ProfileError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return string.Join("; ", errors.Select(error => $"{error.Code}: {error.Message}"));
    }
}
