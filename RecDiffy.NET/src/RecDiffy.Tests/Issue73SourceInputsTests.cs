using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// Issue 73, the reads of the trading rules in a format version 2 profile. A field that holds nothing reports why it holds
// nothing, and not one reason for all of them. The format version 1 read is a copy of WhenMatcher.Text, so it can only be called
// by a rule that holds no compiled read: it throws for one that does.
public class Issue73SourceInputsTests
{
    private static readonly RuleRegistry Registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static RowContext Row(params (string Column, object? Value)[] cells) =>
        RowContext.Create("L1", Side.Left, cells.ToDictionary(cell => cell.Column, cell => cell.Value, StringComparer.Ordinal));

    private static RowContext Empty(RowContext row, string field, FieldType type, EmptyReason reason) =>
        row.Write(field, CanonicalCell.Null(type, reason), "seed", null, null);

    public static TheoryData<EmptyReason> Unestablished =>
        new()
        {
            EmptyReason.ErasedByRule,
            EmptyReason.Unreadable,
            EmptyReason.ColumnAbsent,
            EmptyReason.ConditionUnknown,
            EmptyReason.MembersDisagree,
            EmptyReason.IncompleteSum,
            EmptyReason.Overflow,
        };

    [Theory]
    [MemberData(nameof(Unestablished))]
    public void A_text_field_that_holds_nothing_reports_why_it_holds_nothing(EmptyReason reason)
    {
        var row = Empty(Row(), "Code", FieldType.Symbol, reason);

        var input = SourceInputs.Text(row, ReadSource.Field, "Code");

        Assert.Equal(new TextInput(InputState.Unknown, null, reason), input);
    }

    [Theory]
    [MemberData(nameof(Unestablished))]
    public void A_number_field_that_holds_nothing_reports_why_it_holds_nothing(EmptyReason reason)
    {
        var row = Empty(Row(), "Quantity", FieldType.Decimal, reason);

        var input = SourceInputs.Number(row, ReadSource.Field, "Quantity", CultureInfo.InvariantCulture.NumberFormat);

        Assert.Equal(InputState.Unknown, input.State);
        Assert.Equal(reason, input.Why);
    }

    [Fact]
    public void A_text_field_that_no_rule_wrote_reports_that_it_was_never_written()
    {
        var input = SourceInputs.Text(Row(), ReadSource.Field, "Code");

        Assert.Equal(new TextInput(InputState.Unknown, null, EmptyReason.NeverWritten), input);
    }

    [Fact]
    public void A_number_field_that_no_rule_wrote_reports_that_it_was_never_written()
    {
        var input = SourceInputs.Number(Row(), ReadSource.Field, "Quantity", CultureInfo.InvariantCulture.NumberFormat);

        Assert.Equal(InputState.Unknown, input.State);
        Assert.Equal(EmptyReason.NeverWritten, input.Why);
    }

    [Fact]
    public void A_field_whose_source_stated_a_blank_is_still_a_blank()
    {
        var row = Empty(Empty(Row(), "Code", FieldType.Symbol, EmptyReason.BlankInSource), "Quantity", FieldType.Decimal, EmptyReason.BlankInSource);

        Assert.Equal(TextInput.Blank, SourceInputs.Text(row, ReadSource.Field, "Code"));
        Assert.Equal(InputState.Blank, SourceInputs.Number(row, ReadSource.Field, "Quantity", CultureInfo.InvariantCulture.NumberFormat).State);
    }

    // The side.resolve whose code names a field that no rule wrote: the side is unknown because nothing wrote the code.
    [Fact]
    public void Side_resolve_over_a_code_that_no_rule_wrote_leaves_the_side_unknown_for_that_reason()
    {
        var call = new RuleCall(
            "side.resolve",
            null,
            ImmutableDictionary<string, string>.Empty.Add("code", "Code").Add("quantity", "Qty"),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var settings = new RuleSettings(MidpointMode.ToEven, CultureInfo.InvariantCulture, StrictDateFormats: true) { RefuseBeyondScale = true, Columns = new HashSet<string>(["Qty"], StringComparer.Ordinal) };
        Assert.True(Registry.TryGet("side.resolve", out var registration));
        var rule = registration.CreateWithSettings(call, new FieldSchema([new("Code", FieldType.Symbol, FieldRole.Identity, 0)]), settings);

        var row = Row(("Qty", "5"));
        rule.Apply(ref row);

        Assert.True(row.Values["Side"].IsNull);
        Assert.Equal(EmptyReason.NeverWritten, row.EmptyReasonOf("Side"));
    }

    [Fact]
    public void The_format_version_1_text_read_throws_for_a_rule_that_holds_a_compiled_read()
    {
        var row = Row(("Persp", "Client"));

        Assert.Equal("Client", SourceInputs.LegacyText(row, "Persp", null));
        Assert.Throws<InvalidOperationException>(() => SourceInputs.LegacyText(row, "Persp", ReadSource.Column));
        Assert.Throws<InvalidOperationException>(() => SourceInputs.LegacyText(row, "Persp", ReadSource.Field));
    }

    [Fact]
    public void The_format_version_1_number_read_throws_for_a_rule_that_holds_a_compiled_read()
    {
        var row = Row(("Qty", "5"));
        var format = CultureInfo.InvariantCulture.NumberFormat;

        Assert.Equal(5m, SourceInputs.LegacyNumber(row, "Qty", format, null));
        Assert.Throws<InvalidOperationException>(() => SourceInputs.LegacyNumber(row, "Qty", format, ReadSource.Column));
        Assert.Throws<InvalidOperationException>(() => SourceInputs.LegacyNumber(row, "Qty", format, ReadSource.Field));
    }
}
