using System.Collections.Immutable;

namespace RecDiffy;

// What the reader accepted and did not use becomes an error in a profile of format version 2.
internal static class StrictReaderChecks
{
    private const string UnknownArgument = "UnknownArgument";

    // Every reader diagnostic, with its own code, in the order of the profile text. The message names the path.
    public static IEnumerable<ProfileError> ReaderErrors(ProfileDocument document) =>
        document.Diagnostics.Select(diagnostic => new ProfileError(
            diagnostic.Code,
            diagnostic.Message.StartsWith(diagnostic.Path, StringComparison.Ordinal) ? diagnostic.Message : $"{diagnostic.Path}: {diagnostic.Message}"));

    // A rule that declares its arguments reads no others. A rule that declares nothing is not checked.
    public static IEnumerable<ProfileError> Arguments(ProfileDocument document, RuleRegistry registry) =>
        document.Normalization
            .OrderBy(side => side.Key, StringComparer.Ordinal)
            .SelectMany(side => ProfileValidation.Phases(side.Value).SelectMany(phase => phase.Calls.SelectMany((call, index) =>
                registry.TryGet(call.Rule, out var registration) && registration.Declaration is { } declaration
                    ? CallErrors($"normalization.{side.Key}.{phase.Phase}[{index.ToInvariant()}]", call, declaration)
                    : [])));

    private static IEnumerable<ProfileError> CallErrors(string location, RuleCall call, RuleDeclaration declaration)
    {
        var given = call.Strings.Keys.Select(name => (Name: name, Kind: ArgumentKind.Scalar))
            .Concat(call.Lists.Keys.Select(name => (Name: name, Kind: ArgumentKind.List)))
            .Concat(call.Maps.Keys.Select(name => (Name: name, Kind: ArgumentKind.Map)))
            .OrderBy(argument => argument.Name, StringComparer.Ordinal);
        var reads = declaration.Arguments.Keys.Order(StringComparer.Ordinal).Aggregate(string.Empty, (joined, name) => joined.Length == 0 ? name : joined + ", " + name);
        return given.Select(argument => declaration.Arguments.TryGetValue(argument.Name, out var expected) switch
        {
            false => new ProfileError(
                UnknownArgument,
                $"{location}.{argument.Name}: {call.Rule} does not read '{argument.Name}', so it would be ignored. It reads: {reads}."),
            true when expected != argument.Kind => new ProfileError(
                "InvalidParameter",
                $"{location}.{argument.Name}: {call.Rule} reads '{argument.Name}' as {Describe(expected)}, but it is written as {Describe(argument.Kind)}, so it would be ignored."),
            true => null,
        }).OfType<ProfileError>();
    }

    private static string Describe(ArgumentKind kind) => kind switch
    {
        ArgumentKind.Scalar => "text or a number",
        ArgumentKind.List => "a list",
        _ => "an object",
    };
}
