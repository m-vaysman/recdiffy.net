using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// B1c. A blank cell written over a value the field already holds erases that value: the field is not a blank in the source.
public class SemanticsGroupB1cTests
{
    private static string Writer(string column, string key) =>
        "{ \"rule\": \"decimal.parse\", \"from\": \"" + column + "\", \"to\": \"Amount\", \"when\": { \"field\": \"K\", \"equals\": \"" + key + "\" } }";

    private static string Profile() => SemanticsGroupAHarness.Profile(
        [KeyField, Field("K", "Symbol", "Identity"), Field("Amount", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("K", "K")], [Writer("A", "1"), Writer("B", "2"), Writer("Empty", "1")]),
        "");

    [Fact]
    public void A_blank_written_over_a_known_value_is_erased_by_rule_on_both_sides()
    {
        var result = Run(Profile(), "Id,Ref,K,A,B,Empty\nL1,T1,1,5.00,6.00,", "Id,Ref,K,A,B,Empty\nR1,T1,1,500.00,6.00,");

        var entry = Assert.Single(result.Entries, item => item.Alignment == Alignment.Matched);
        var evidence = Assert.Single(entry.Evidence);
        Assert.Equal((EvidenceState.UnknownOnBoth, EmptyReason.ErasedByRule, EmptyReason.ErasedByRule), (evidence.State, evidence.Left, evidence.Right));
    }
}
