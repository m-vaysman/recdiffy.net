using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// Run builds the side's source with its rows in the given order, and hands it to the run. A null order is the fixed order.
internal sealed record GoldenSide(IReadOnlyList<string> Columns, int Count, Func<IReadOnlyList<int>?, Func<RecordSource, IReconciliationResult>, IReconciliationResult> Run);
