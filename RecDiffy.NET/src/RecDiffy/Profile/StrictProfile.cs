using System.Collections.Immutable;

namespace RecDiffy;

// Format version 2 is strict: a profile states everything the engine runs, and what it cannot run as written it refuses.
// This is the one place the compiler asks for those checks. A profile of any other format version gets none of them, except the refusal of a conserve tolerance a document built in code carries.
internal static class StrictProfile
{
    public static IEnumerable<ProfileError> Errors(ProfileDocument document, RuleRegistry registry, IReadOnlyDictionary<string, SideCompilation> sides) =>
        document.FormatVersion is 2
            ? [.. StrictReaderChecks.ReaderErrors(document), .. StrictReaderChecks.Arguments(document, registry), .. StrictScales.Errors(document), .. StrictCombine.Errors(document), .. StrictConserveTolerance.Errors(document), .. StrictColumns.Errors(document), .. StrictWriters.Errors(document, registry, sides)]
            : [.. StrictConserveTolerance.OutsideVersion2(document)];

    // The checks that need no registry and no compiled side, so they still run when compile stops early on a duplicate field.
    public static IEnumerable<ProfileError> EarlyErrors(ProfileDocument document) =>
        document.FormatVersion is 2 ? StrictReaderChecks.ReaderErrors(document) : [];
}
