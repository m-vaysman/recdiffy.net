using RecDiffy.Rules;

namespace RecDiffy.Tests;

// Issue 73, stabilization. When two rules write an empty value to one field, the less favourable reason is the one the field
// keeps, whichever rule ran first. A stated blank is the most favourable reason, because two stated blanks agree. Every other
// reason is an unknown. The reason is not part of cell equality, so the order of writes must not decide it by accident.
public class Issue73EmptyReasonTests
{
    private static readonly Dictionary<string, object?> NoCells = new(StringComparer.Ordinal);

    private static RowContext Row() => RowContext.Create("k", Side.Left, NoCells) with { KeepsLessFavourableReason = true };

    private static RowContext Empty(RowContext row, EmptyReason reason, FieldType type = FieldType.Decimal) =>
        row.Write("F", CanonicalCell.Null(type, reason), "rule", null, null);

    private static EmptyReason Meet(EmptyReason first, EmptyReason second) =>
        Empty(Empty(Row(), first), second).EmptyReasonOf("F");

    public static TheoryData<EmptyReason> Unknowns => new()
    {
        EmptyReason.NeverWritten,
        EmptyReason.ErasedByRule,
        EmptyReason.Unreadable,
        EmptyReason.MembersDisagree,
        EmptyReason.IncompleteSum,
        EmptyReason.Overflow,
        EmptyReason.ColumnAbsent,
        EmptyReason.ConditionUnknown,
    };

    public static TheoryData<EmptyReason, EmptyReason> Pairs()
    {
        EmptyReason[] all = [EmptyReason.BlankInSource, .. Enum.GetValues<EmptyReason>().Where(reason => reason is not (EmptyReason.NotEmpty or EmptyReason.BlankInSource))];
        var data = new TheoryData<EmptyReason, EmptyReason>();
        foreach (var first in all)
        {
            foreach (var second in all)
                data.Add(first, second);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Unknowns))]
    public void An_unknown_written_after_a_stated_blank_wins(EmptyReason unknown) =>
        Assert.Equal(unknown, Meet(EmptyReason.BlankInSource, unknown));

    [Theory]
    [MemberData(nameof(Unknowns))]
    public void An_unknown_written_before_a_stated_blank_wins(EmptyReason unknown) =>
        Assert.Equal(unknown, Meet(unknown, EmptyReason.BlankInSource));

    [Fact]
    public void Two_stated_blanks_stay_a_stated_blank() =>
        Assert.Equal(EmptyReason.BlankInSource, Meet(EmptyReason.BlankInSource, EmptyReason.BlankInSource));

    [Theory]
    [MemberData(nameof(Pairs))]
    public void The_reason_a_field_keeps_does_not_depend_on_which_empty_write_came_first(EmptyReason first, EmptyReason second) =>
        Assert.Equal(Meet(first, second), Meet(second, first));

    [Theory]
    [MemberData(nameof(Pairs))]
    public void A_stated_blank_survives_only_when_both_writes_are_stated_blanks(EmptyReason first, EmptyReason second) =>
        Assert.Equal(first is EmptyReason.BlankInSource && second is EmptyReason.BlankInSource, Meet(first, second) is EmptyReason.BlankInSource);

    [Theory]
    [MemberData(nameof(Pairs))]
    public void A_third_empty_write_does_not_make_the_field_more_favourable(EmptyReason first, EmptyReason second)
    {
        var kept = Meet(first, second);

        var afterBlank = Empty(Empty(Empty(Row(), first), second), EmptyReason.BlankInSource);

        Assert.Equal(kept, afterBlank.EmptyReasonOf("F"));
    }

    [Fact]
    public void The_cell_written_last_gives_the_type_the_field_now_has()
    {
        var row = Empty(Empty(Row(), EmptyReason.BlankInSource, FieldType.Decimal), EmptyReason.Unreadable, FieldType.Text);

        Assert.Equal(FieldType.Text, row.Values["F"].Type);
        Assert.Equal(EmptyReason.Unreadable, row.EmptyReasonOf("F"));
    }

    [Fact]
    public void A_value_written_over_an_empty_cell_replaces_it()
    {
        var row = Empty(Row(), EmptyReason.Unreadable).Write("F", CanonicalCell.FromDecimal(4m), "rule", null, null);

        Assert.False(row.IsNull("F"));
        Assert.Equal(EmptyReason.NotEmpty, row.EmptyReasonOf("F"));
    }

    [Fact]
    public void An_empty_cell_written_over_a_value_erases_it_as_before()
    {
        var row = Row().Write("F", CanonicalCell.FromDecimal(4m), "rule", null, null);

        Assert.Equal(EmptyReason.ErasedByRule, Empty(row, EmptyReason.NotEmpty).EmptyReasonOf("F"));
    }

    [Fact]
    public void A_null_written_without_a_reason_is_classified_and_then_meets_the_reason_already_held()
    {
        var unreadable = Empty(Row(), EmptyReason.Unreadable);

        var row = unreadable.Write("F", CanonicalCell.Null(FieldType.Decimal), "rule", null, null);

        Assert.Equal(EmptyReason.Unreadable, row.EmptyReasonOf("F"));
    }

    [Fact]
    public void Each_write_still_adds_a_trace_step()
    {
        var row = Empty(Empty(Row(), EmptyReason.BlankInSource), EmptyReason.Unreadable);

        Assert.Equal(2, row.Traces.Count);
    }
}
