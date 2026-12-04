using System.Collections.Immutable;
using System.Data;
using System.Globalization;
using System.Net;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One parsed file: its data rows and the record count on its last line, when it has one.</summary>
internal sealed record FinraFile(ImmutableArray<string[]> Rows, int? Trailer);
