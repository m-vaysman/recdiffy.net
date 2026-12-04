using RecDiffy.RulePacks.Trading;
using Xunit.Abstractions;
using static RecDiffy.Tests.Issue73FormatOneGrid;

#pragma warning disable CS0618 // The replaced attributions are the release these tests compare the registered ones with.

namespace RecDiffy.Tests;

// Issue 73, decision D15, as a guard rather than a list of cases. A generated grid of format version 1 net cash and pro rata
// entries (Issue73FormatOneGrid) runs through the registered attributions and through the attributions that ran before the read
// contract (DomainNetCashAttribution, and ProRataToQuantityAttribution, which did not change), registered in their place with no
// inputs declared, so that the engine's own gate has nothing to add. For every entry, every field of the result must be as
// favourable as before or less favourable (Exact, then WithinTolerance, then Break), and where a field's outcome is the same, so is
// its attribution. The cases that are less favourable must be of the kinds docs/RESULTS.md lists, and none may be a field that was
// already inside its own numeric tolerance. The grid varies how the asset class and the side are declared and written (written,
// not declared, written only when a condition holds, declared as Text), how the accrued and the fees are written (also by a rule
// whose condition is false on the row, and the fees inferred from net cash or explained pro rata), and the order the fields are
// declared in. It does not vary a term that is Text, Date or Identifier, an attribution registered by a caller, a group sum, or a
// profile built in code. Every profile declares its culture.
public class Issue73FormatOneDifferentialTests(ITestOutputHelper output)
{
    private static readonly RuleRegistry Current = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly RuleRegistry Released = Current with
    {
        Attributions = AttributionRegistry.Empty.Register(new DomainNetCashAttribution()).Register(new ProRataToQuantityAttribution()),
    };

    private static Report Compare(bool proRata, int perShape) =>
        Issue73FormatOneGrid.Compare(proRata, perShape, batch => RunWith(Released, batch), batch => RunWith(Current, batch));

    [Fact]
    public void Net_cash_in_format_1_is_never_more_favourable_than_before_and_names_the_same_roots_where_the_outcome_is_the_same()
    {
        var report = Compare(proRata: false, perShape: 0);

        output.WriteLine($"net cash: {report.Cases} cases, {report.Refused} profiles refused alike, {report.Equal} equal, {report.Less} less favourable fields, {report.More} more favourable, {report.AttributionDiffers} attribution differs, {report.OtherDiffers} other");
        output.WriteLine(string.Join("\n", report.Kinds.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine("reached with no other kind listed:\n" + string.Join("\n", report.Alone.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine(string.Join("\n", report.LessFavourable.Where(finding => finding.Field is "NetCash" && Kinds(finding).Length == 1).GroupBy(finding => Kinds(finding)[0], StringComparer.Ordinal)
            .SelectMany(group => group.Take(1).Select(finding => $"  e.g. [{group.Key}] {finding.Case.Describe()}: {finding.Before} [{finding.BeforeTo}] to {finding.Now} [{finding.NowTo}]"))));
        Assert.True(report.Cases >= 50_000, "The grid is tens of thousands of cases.");
        Assert.All(ListedKinds, kind => Assert.True(report.Kinds.ContainsKey(kind), kind));
        Assert.All(ListedKinds, kind => Assert.True(report.Alone.ContainsKey(kind), "never reached with no other kind listed: " + kind));
        Assert.True(report.Offenders.Length == 0, string.Join("\n", report.Offenders.Take(25)) + $"\n({report.Offenders.Length} in all)");
    }

    [Fact]
    public void Pro_rata_in_format_1_is_never_more_favourable_than_before_and_is_never_less_favourable_either()
    {
        var report = Compare(proRata: true, perShape: 0);

        output.WriteLine($"pro rata: {report.Cases} cases, {report.Equal} equal, {report.Less} less favourable fields, {report.More} more favourable, {report.AttributionDiffers} attribution differs, {report.OtherDiffers} other");
        Assert.True(report.Cases >= 1_000, "The grid is a thousand cases.");
        Assert.True(report.Offenders.Length == 0, string.Join("\n", report.Offenders.Take(25)) + $"\n({report.Offenders.Length} in all)");
    }

    // Net cash is finished after its roots, whatever order the fields are declared in, and pro rata on the fees is settled before it.
    [Fact]
    public void The_order_the_fields_are_declared_in_does_not_change_a_format_1_result()
    {
        var (cases, differences) = OrderDifferences(batch => RunWith(Current, batch));
        var (releasedCases, releasedDifferences) = OrderDifferences(batch => RunWith(Released, batch));

        output.WriteLine($"{cases} cases of the registered attributions and {releasedCases} of the release before, each run in a second order of the fields");
        Assert.True(cases >= 10_000, "The grid declares the fields in other orders for thousands of cases.");
        Assert.Equal(cases, releasedCases);
        Assert.True(differences.Length == 0, string.Join(Environment.NewLine, differences.Take(25)) + $" ({differences.Length} in all)");
        Assert.True(releasedDifferences.Length == 0, string.Join(Environment.NewLine, releasedDifferences.Take(25)) + $" ({releasedDifferences.Length} in all)");
    }
}
