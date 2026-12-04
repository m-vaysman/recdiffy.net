using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.Excel.Facts;

internal static class Ordering
{
    public static Func<string, int> Currencies(IReadOnlyList<string> order) =>
        currency => order.Select((code, index) => (code, index)).Where(pair => pair.code == currency).Select(pair => pair.index).DefaultIfEmpty(order.Count).First();

    public static int Status(DateOnly? settle, DateOnly asOf) => settle switch
    {
        null => 3,
        { } date when date < asOf => 0,
        { } date when date == asOf => 1,
        _ => 2,
    };

    public static IEnumerable<string> SortCurrencies(IEnumerable<string> currencies, IReadOnlyList<string> order)
    {
        var rank = Currencies(order);
        return currencies.Distinct(StringComparer.Ordinal).OrderBy(rank).ThenBy(currency => currency, StringComparer.Ordinal);
    }
}
