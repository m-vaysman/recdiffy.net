using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73FormatOneGrid;

#pragma warning disable CS0618 // The replaced attributions are the release these tests compare the registered ones with.

namespace RecDiffy.Tests;

// Issue 73, decision D19 (a), checked on what a profile author can observe. The rule of docs/RESULTS.md says a format version 1 net cash
// difference stays a Break with no attribution when "the field's own tolerance does not accept the difference", and defines that as: the
// field would be a Break if it had no "attributed" beside it. For each hand-made trade of Issue73FormatOneKindsTests, under each tolerance
// beside "attributed" (none, absolute, relative, both, each with and without a "when" on the Gate column that holds or does not hold),
// the twin profile is identical except that net cash has no "attributed". The twin's net cash is a Break exactly when the rule's
// predicate (Issue73FormatOneRule, computed from the case alone) says the tolerance does not accept the difference, and the original is a
// Break with no roots exactly then, and as the release gave it otherwise.
public class Issue73FormatOneTwinTests
{
    private static readonly RuleRegistry Current = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly RuleRegistry Released = Current with
    {
        Attributions = AttributionRegistry.Empty.Register(new DomainNetCashAttribution()).Register(new ProRataToQuantityAttribution()),
    };

    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    // The trades differ by 0.50 (the fee moves) or by 1.00 (the price moves by 0.01 on 100 units). A bound of 0.25 accepts neither, 0.50 accepts the first, 1 both.
    private static readonly (string Name, Own? Own)[] Tolerances =
    [
        ("none", null),
        ("absolute 6", Own.Plain),
        ("absolute 0.25", new Own(0.25m, null, false)),
        ("absolute 0.50", new Own(0.50m, null, false)),
        ("absolute 1", new Own(1m, null, false)),
        ("relative 0.00004", new Own(null, 0.00004m, false)),
        ("relative 0.0001", new Own(null, 0.0001m, false)),
        ("relative 0.0003", Own.RelativeOnly),
        ("absolute 2 or relative 0.00005", Own.AbsoluteOrRelative),
        ("absolute 0.25 or relative 0.00004", new Own(0.25m, 0.00004m, false)),
        ("conditional absolute 6", Own.ConditionalAbsolute),
        ("conditional absolute 0.25", new Own(0.25m, null, true)),
        ("conditional relative 0.0003", new Own(null, 0.0003m, true)),
    ];

    private static Shape Shaped(string[] kind, Own? own) =>
        new(Enum.Parse<Role>(kind[0]), Enum.Parse<Role>(kind[1]), Enum.Parse<Role>(kind[2]), Enum.Parse<Role>(kind[3]), own is not null, Enum.Parse<Selector>(kind[4]), Enum.Parse<Selector>(kind[5]), Beside: own);

    private static Case Trade(Shape shape, bool priceMoves, string gate) =>
        new("1", shape, (100m, 100m), priceMoves ? (10m, 10.01m) : (10m, 10m), (5m, 5m), priceMoves ? (0.5m, 0.5m) : (0m, 0.5m), ("Equity", "Equity"), ("BUY", "BUY"), 0m, EnUs, (gate, gate));

    private static Entry Run(RuleRegistry registry, Case grid) => RunWith(registry, new Batch(0, grid.Shape, EnUs, false, [grid]))!["C1"];

    [Fact]
    public void The_twin_without_attributed_is_a_break_exactly_where_the_rule_says_the_tolerance_does_not_accept_the_difference()
    {
        var failures = new List<string>();
        var (twinBreaks, twinWithin) = (0, 0);
        var (kept, declined) = (0, 0);
        foreach (var row in Issue73FormatOneKindsTests.Kinds)
        {
            var (kind, priceMoves, gate) = ((string)row[0], (bool)row[7], (string)row[8]);
            foreach (var (name, own) in Tolerances)
            {
                // A gate of Y can be flipped to N where no rule of the shape is gated: it only decides the tolerance's own condition.
                foreach (var held in gate is "Y" ? new[] { "Y", "N" } : [gate])
                {
                    var grid = Trade(Shaped([.. row.Skip(1).Take(6).Select(cell => (string)cell)], own), priceMoves, held);
                    var twin = grid with { Shape = grid.Shape with { Attributed = false } };
                    var where = $"{kind}; tolerance {name}; gate {held}";

                    var notAccepted = Issue73FormatOneRule.NotAcceptedByItsOwnTolerance(grid);
                    var twinNet = Run(Current, twin).Fields.GetValueOrDefault("NetCash") ?? new Seen(FieldOutcome.Exact, "", 0m);
                    if ((twinNet.Outcome is FieldOutcome.Break) != notAccepted || twinNet.Outcome is FieldOutcome.Exact)
                        failures.Add($"{where}: without attributed net cash is {twinNet.Outcome}, the rule says the tolerance {(notAccepted ? "does not accept" : "accepts")} the difference");
                    if (twinNet.Outcome is FieldOutcome.Break)
                        twinBreaks++;
                    else
                        twinWithin++;

                    var was = Run(Released, grid).Fields["NetCash"];
                    var now = Run(Current, grid).Fields["NetCash"];
                    var explained = Issue73FormatOneRule.ExplainedByTheRelease(grid, was) && Issue73FormatOneRule.Unavailable(grid);
                    if (was.Outcome is not FieldOutcome.WithinTolerance)
                        failures.Add($"{where}: the release did not explain it ({was.Outcome})");
                    else if (explained && Issue73FormatOneRule.IsBreakWithNoRoots(now) is false)
                        failures.Add($"{where}: not accepted and unavailable, yet net cash is {now.Outcome} [{now.AttributedTo}]");
                    else if (explained is false && now != was)
                        failures.Add($"{where}: accepted, yet net cash is {now.Outcome} [{now.AttributedTo}] and the release gave {was.Outcome} [{was.AttributedTo}]");
                    if (explained)
                        declined++;
                    else
                        kept++;
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures.Take(25)) + $" ({failures.Count} in all)");
        Assert.True(twinBreaks >= 100 && twinWithin >= 100, $"Both outcomes of the twin are reached: {twinBreaks} breaks, {twinWithin} within tolerance.");
        Assert.True(declined >= 100 && kept >= 100, $"Both outcomes of the original are reached: {declined} declined, {kept} kept.");
    }
}
