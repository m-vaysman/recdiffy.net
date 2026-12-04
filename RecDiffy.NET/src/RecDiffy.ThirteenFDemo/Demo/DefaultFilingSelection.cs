using RecDiffy.ThirteenF;

namespace RecDiffy.ThirteenFDemo.Demo;

public sealed record DefaultFilingSelection(
    int PriorYear,
    IReadOnlyList<FilingRef> PriorFilings,
    FilingRef? Prior,
    int CurrentYear,
    IReadOnlyList<FilingRef> CurrentFilings,
    FilingRef? Current);
