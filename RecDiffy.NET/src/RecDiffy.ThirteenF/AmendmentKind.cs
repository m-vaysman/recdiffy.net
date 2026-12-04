using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace RecDiffy.ThirteenF;

internal enum AmendmentKind
{
    None,
    Restatement,
    NewHoldings,
}
