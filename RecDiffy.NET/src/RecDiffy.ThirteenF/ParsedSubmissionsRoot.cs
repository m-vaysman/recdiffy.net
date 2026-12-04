using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace RecDiffy.ThirteenF;

internal sealed record ParsedSubmissionsRoot(
    string Cik,
    string ManagerName,
    ImmutableArray<SubmissionFiling> RecentFilings,
    ImmutableArray<SubmissionsArchiveFile> ArchiveFiles);
