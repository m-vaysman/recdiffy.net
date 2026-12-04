using System.Collections.Immutable;

namespace RecDiffy;

// Format version 2 is strict: a profile states everything the engine runs, and what it cannot run as written it refuses.
// This is the one place the compiler asks for those checks. A profile of any other format version gets none of them, except the refusal of a conserve tolerance a document built in code carries.
internal static class StrictProfile
{
    public static IEnumerable<ProfileError> Errors(ProfileDocument document, RuleRegistry registry, IReadOnlyDictionary<string, SideCompilation> sides) =>
        document.FormatVersion is 2
            ? [.. StrictReaderChecks.ReaderErrors(document), .. StrictReaderChecks.Arguments(document, registry), .. StrictScales.Errors(document), .. StrictCombine.Errors(document), .. StrictConserveTolerance.Errors(document), .. StrictColumns.Errors(document), .. StrictWriters.Errors(document, registry, sides)]
            : [.. StrictConserveTolerance.OutsideVersion2(document), .. StrictOperands.OutsideVersion2(document)];

    // What every condition, rule argument and attribution of a format version 2 profile reads, decided here once, with the
    // refusal of a name that stands for nothing. A profile of any other format version has no read contract.
    public static ReadResolution Reads(ProfileDocument document, RuleRegistry registry, IReadOnlyDictionary<string, SideCompilation> sides) =>
        document.FormatVersion is 2 ? ReadResolver.Resolve(document, registry, sides) : ReadResolution.None;

    // The source columns a side of a format version 2 profile lists, which the side's rules are built with.
    public static IReadOnlySet<string>? Columns(ProfileDocument document, string side) =>
        document.FormatVersion is 2 ? ReadResolver.Listed(document, side) : null;

    // The checks that need no registry and no compiled side, so they still run when compile stops early on a duplicate field.
    public static IEnumerable<ProfileError> EarlyErrors(ProfileDocument document) =>
        document.FormatVersion is 2 ? StrictReaderChecks.ReaderErrors(document) : [];
}
