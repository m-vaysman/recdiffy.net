using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace RecDiffy.ThirteenF;

internal sealed record SubmissionFiling(
    string AccessionNumber,
    DateOnly PeriodOfReport,
    DateOnly Filed,
    string AcceptanceKey,
    string FormType,
    string? PrimaryDocumentFileName,
    AmendmentKind AmendmentKind = AmendmentKind.None)
{
    public FilingRef ToFilingRef(string normalizedCik) =>
        new(normalizedCik, PeriodOfReport, Filed, AccessionNumber, FormType);

    public static SubmissionFiling FromFilingRef(FilingRef filing) =>
        new(filing.AccessionNumber, filing.PeriodOfReport, filing.Filed, "", filing.FormType, null);
}
