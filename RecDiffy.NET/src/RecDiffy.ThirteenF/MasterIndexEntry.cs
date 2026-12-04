using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace RecDiffy.ThirteenF;

internal sealed record MasterIndexEntry(string Cik, string Name, DateOnly Filed);
