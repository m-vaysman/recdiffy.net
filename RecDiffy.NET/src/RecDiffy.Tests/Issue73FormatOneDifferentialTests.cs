using RecDiffy.RulePacks.Trading;
using Xunit.Abstractions;
using static RecDiffy.Tests.Issue73FormatOneGrid;

#pragma warning disable CS0618 // The replaced attributions are the release these tests compare the registered ones with.

namespace RecDiffy.Tests;

// Issue 73, decisions D15 and D18, as a guard rather than a list of cases. A generated grid of format version 1 net cash and pro rata
// entries (Issue73FormatOneGrid) runs through the registered attributions and through the attributions that ran before the read
// contract (DomainNetCashAttribution, and ProRataToQuantityAttribution, which did not change), registered in their place with no
// inputs declared, so that the engine's own gate has nothing to add. For every entry, every field of the result must be as
// favourable as before or less favourable (Exact, then WithinTolerance, then Break), and where a field's outcome is the same, so is
// its attribution. Whether a net cash field is less favourable is decided by the rule docs/RESULTS.md states, computed from the
// generated case alone (Issue73FormatOneRule), and checked in both directions: (ii) every less favourable field is a net cash field the
// release explained, that the rule says is unavailable, that its own tolerance does not accept, and is now a Break that names no roots; (iii) every
// net cash field the release explained, that its own tolerance does not accept, that the rule says is unavailable, is now a Break that names no roots.
// The examples the document lists are labels: the grid must reach each on its own, but a result does not pass because it has one. The
// grid varies how each term is declared, compared and written (compared, exempt, declared with role Identity, not declared, written
// only when a condition holds, declared Text, read from a column the source lacks, inferred by fees.inferFromNet, explained pro
// rata), how AssetClass and Side are declared and written (written, not declared, written only when a condition holds, written by two
// exclusive rules, declared Text, read from a column the source lacks), the asset classes, sides, gates and amounts on the rows, the
// placement of the tolerance, and the order the fields are declared in. The product of all of them is too large to run, so the last
// family is a sample of it by a fixed stride. It does not vary a term or a selector of another type (Date, Identifier, a selector
// declared Decimal), an attribution registered by a caller, a group sum, or a profile built in code. Every profile declares its culture.
public class Issue73FormatOneDifferentialTests(ITestOutputHelper output)
{
    private static readonly RuleRegistry Current = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly RuleRegistry Released = Current with
    {
        Attributions = AttributionRegistry.Empty.Register(new DomainNetCashAttribution()).Register(new ProRataToQuantityAttribution()),
    };

    // The ways a net cash difference can stand against a tolerance beside attributed that is not the plain absolute one, each of which the grid must reach.
    private static readonly string[] ToleranceOutcomes =
    [
        "conditional absolute 6, accepts",
        "conditional absolute 6, would accept if its condition held",
        "conditional absolute 6, does not accept",
        "relative 0.0003, accepts",
        "relative 0.0003, does not accept",
        "absolute 2 or relative 0.00005, accepts",
        "absolute 2 or relative 0.00005, does not accept",
    ];

    private static Report Compare(bool proRata, int perShape) =>
        Issue73FormatOneGrid.Compare(proRata, perShape, batch => RunWith(Released, batch), batch => RunWith(Current, batch));

    [Fact]
    public void Net_cash_in_format_1_is_never_more_favourable_than_before_and_names_the_same_roots_where_the_outcome_is_the_same()
    {
        var report = Compare(proRata: false, perShape: 0);

        output.WriteLine($"net cash: {report.Cases} cases, {report.Refused} profiles refused alike, {report.Equal} equal, {report.Less} less favourable fields ({report.WithoutExampleKind} with no example kind), {report.More} more favourable, {report.AttributionDiffers} attribution differs, {report.OtherDiffers} other");
        output.WriteLine($"the release explained {report.Explained} net cash fields that their own tolerance does not accept, the rule says {report.Declined} of them are unavailable; rule (ii) broken {report.BrokenLess} times, rule (iii) broken {report.BrokenConverse} times");
        output.WriteLine($"{report.FromConditionalTolerance} net cash fields are less favourable only because the condition of the tolerance beside attributed does not hold on the entry");
        output.WriteLine("net cash differences against the tolerance beside attributed, where it is not the plain absolute one:\n" + string.Join("\n", report.Tolerances.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine(string.Join("\n", report.Kinds.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine("declined explanations, by the reason the rule gives:\n" + string.Join("\n", report.Reasons.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine("explanations the release gave that stay available, by how an input is declared or written:\n" + string.Join("\n", report.Available.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine("reached with no other kind listed:\n" + string.Join("\n", report.Alone.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine(string.Join("\n", report.LessFavourable.Where(finding => finding.Field is "NetCash" && Kinds(finding).Length == 1).GroupBy(finding => Kinds(finding)[0], StringComparer.Ordinal)
            .SelectMany(group => group.Take(1).Select(finding => $"  e.g. [{group.Key}] {finding.Case.Describe()}: {finding.Before} [{finding.BeforeTo}] to {finding.Now} [{finding.NowTo}]"))));
        Assert.True(report.Offenders.Length == 0, string.Join("\n", report.Offenders.Take(25)) + $"\n({report.Offenders.Length} in all)");
        Assert.True(report.Cases >= 100_000, "The grid is over a hundred thousand cases.");
        Assert.True(report.Declined >= 1_000 && report.Declined < report.Explained, "The rule declines thousands of explanations, and not all of them.");
        Assert.All(Issue73FormatOneRule.AllReasons, reason => Assert.True(report.Reasons.ContainsKey(reason), "never the reason of a declined explanation: " + reason));
        Assert.All(ListedKinds, kind => Assert.True(report.Kinds.ContainsKey(kind), kind));
        Assert.True(report.FromConditionalTolerance >= 100, "Hundreds of net cash fields are less favourable only because a tolerance's own condition does not hold.");
        Assert.All(ToleranceOutcomes, outcome => Assert.True(report.Tolerances.GetValueOrDefault(outcome) >= 100, "the grid reaches too few net cash differences where: " + outcome));
        Assert.All(ListedKinds, kind => Assert.True(report.Alone.ContainsKey(kind), "never reached with no other kind listed: " + kind));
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
