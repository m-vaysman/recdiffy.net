using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCHarness;

namespace RecDiffy.Tests;

// Group C1: a profile of format version 2 is read strictly. Everything the reader reports as ignored (B5) is an error with
// the same code and path, and so are the silent behaviours B5 found but did not report. The same text with formatVersion 1
// compiles as it always did, and reports the new cases as diagnostics only.
public class SemanticsGroupC1Tests
{
    private static ProfileError Refused(string json, string code, string path)
    {
        var errors = Refusal(json);
        var error = Assert.Single(errors, candidate => candidate.Code == code && candidate.Message.StartsWith(path + ":", StringComparison.Ordinal) || candidate.Code == code && candidate.Message.StartsWith(path + " ", StringComparison.Ordinal));
        return error;
    }

    // The profile as version 2 refuses it, and as version 1 still compiles it, with the diagnostic when the reader has one.
    private static ProfileError Closed(Func<int, string> text, string code, string path, bool diagnosed = true)
    {
        var error = Refused(text(2), code, path);
        var compiled = Compile(text(1));
        Assert.Equal(1, compiled.FormatVersion);
        if (diagnosed)
            Assert.Contains(compiled.Diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Path == path);
        return error;
    }

    [Fact]
    public void A_clean_version_two_profile_compiles()
    {
        var compiled = Compile(Build());

        Assert.Equal(2, compiled.FormatVersion);
        Assert.Empty(compiled.Diagnostics);
    }

    [Fact]
    public void A_misspelt_member_is_an_error_with_its_path()
    {
        var error = Closed(
            version => Build(version, diffFields: "\"Amount\": { \"tolerance\": { \"absolute\": 0.01 }, \"tolerence\": { \"absolute\": 5 } }"),
            "UnknownMember",
            "paths[0].diff.fields.Amount.tolerence");

        Assert.Equal("paths[0].diff.fields.Amount.tolerence: 'tolerence' is not a member the reader reads here, so it is ignored.", error.Message);
    }

    [Fact]
    public void D2_a_misspelt_lifecycle_member_is_an_error()
    {
        string[] fields =
        [
            KeyField,
            Field("EventAction", "Symbol", "Lifecycle"),
            Field("EventTarget", "Symbol", "Lifecycle"),
            Field("Counterparty", "Symbol", "Identity"),
            Field("Amount", "Decimal", "Economic", 2),
        ];
        string[] identify = [KeyRule, Symbol("Action", "EventAction"), Symbol("Target", "EventTarget"), Symbol("Cpty", "Counterparty")];
        string[] columns = ["Id", "Ref", "Action", "Target", "Cpty", "Amt"];

        Closed(
            version => Build(
                version,
                fields: string.Join(", ", fields),
                identify: identify,
                columns: columns,
                extra: ", \"consolidation\": { \"left\": { \"lifecyle\": { \"action\": \"EventAction\", \"target\": \"EventTarget\", \"scope\": \"Counterparty\" } } }"),
            "UnknownMember",
            "consolidation.left.lifecyle");
    }

    [Fact]
    public void D3_required_roles_written_as_text_is_an_error()
    {
        string[] fields = [KeyField, Field("Leg", "Symbol", "Package"), Field("Amount", "Decimal", "Economic", 2)];
        string[] identify = [KeyRule, Symbol("Leg", "Leg")];
        string[] columns = ["Id", "Ref", "Leg", "Amt"];

        Closed(
            version => Build(
                version,
                fields: string.Join(", ", fields),
                identify: identify,
                columns: columns,
                extra: ", \"consolidation\": { \"left\": { \"packages\": [ { \"link\": \"TradeId\", \"role\": \"Leg\", \"requiredRoles\": \"PAY,REC\", \"aggregate\": { \"Amount\": \"Sum\" } } ] } }"),
            "WrongType",
            "consolidation.left.packages[0].requiredRoles");
    }

    [Fact]
    public void D4_a_misspelt_phase_is_an_error()
    {
        var error = Closed(
            version => Build(version, validate: ["{ \"rule\": \"required.present\", \"fields\": [\"TradeId\"] }"], validateName: "validat"),
            "UnknownPhase",
            "normalization.left.validat");

        Assert.Equal("normalization.left.validat: 'validat' is not a member the reader reads here, so it is ignored.", error.Message);
    }

    [Fact]
    public void D5_a_role_outside_the_list_is_an_error()
    {
        var error = Closed(
            version => Build(version, fields: string.Join(", ", KeyField, "{ \"name\": \"Amount\", \"type\": \"Decimal\", \"role\": \"99\", \"scale\": 2 }")),
            "LenientEnum",
            "fields[1].role");

        Assert.StartsWith("fields[1].role is '99', which the reader accepts as", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_side_named_other_than_left_or_right_is_an_error()
    {
        Closed(version => Build(version, extra: ", \"consolidation\": { \"Left\": { } }"), "UnknownSide", "consolidation.Left");
    }

    [Fact]
    public void A_repeated_member_is_an_error()
    {
        Closed(
            version => Build(version, fields: string.Join(", ", KeyField, "{ \"name\": \"Amount\", \"type\": \"Decimal\", \"role\": \"Economic\", \"scale\": 2, \"scale\": 0 }")),
            "RepeatedMember",
            "fields[1].scale");
    }

    [Fact]
    public void A_null_value_is_an_error()
    {
        Closed(version => Build(version, parse: ["{ \"rule\": \"decimal.parse\", \"from\": \"Amt\", \"to\": \"Amount\", \"extra\": null }"]), "NullValue", "normalization.left.parse[0].extra", diagnosed: true);
    }

    [Fact]
    public void A_rule_argument_the_rule_does_not_read_is_an_error_on_each_side()
    {
        string[] parse = ["{ \"rule\": \"decimal.parse\", \"from\": \"Amt\", \"froms\": \"Amt\", \"to\": \"Amount\" }"];
        var errors = Refusal(Build(parse: parse));

        Assert.Equal(["normalization.left.parse[0].froms", "normalization.right.parse[0].froms"], errors.Where(error => error.Code == "UnknownArgument").Select(error => error.Message[..error.Message.IndexOf(':', StringComparison.Ordinal)]), StringComparer.Ordinal);
        Assert.Equal(
            "normalization.left.parse[0].froms: decimal.parse does not read 'froms', so it would be ignored. It reads: from, to.",
            errors.First(error => error.Code == "UnknownArgument").Message);
        Assert.Equal(1, Compile(Build(1, parse: parse)).FormatVersion);
    }

    [Fact]
    public void A_rule_that_declares_nothing_is_not_checked_for_arguments()
    {
        var custom = RuleRegistry.CreateCore().Register(
            "custom.copy",
            Rules.RulePhase.Identify,
            ["from", "to"],
            (call, _, _) => new CustomCopy(call.Strings["to"]));
        string[] identify = ["{ \"rule\": \"custom.copy\", \"from\": \"Ref\", \"to\": \"TradeId\", \"whatever\": \"x\" }"];

        Assert.NotNull(Reconciler.Compile(ProfileDocument.Parse(Build(identify: identify)), custom));
    }

    [Fact]
    public void An_argument_written_as_the_wrong_kind_is_an_error()
    {
        var error = Closed(
            version => Build(version, identify: ["{ \"rule\": \"symbol.map\", \"from\": \"Ref\", \"to\": \"TradeId\", \"map\": \"x\" }"]),
            "InvalidParameter",
            "normalization.left.identify[0].map",
            diagnosed: false);

        Assert.Equal("normalization.left.identify[0].map: symbol.map reads 'map' as an object, but it is written as text or a number, so it would be ignored.", error.Message);
    }

    [Fact]
    public void Max_group_size_on_a_shared_reference_pass_is_an_error()
    {
        var error = Closed(
            version => Build(version, passes: Pass("match.sharedRef", "\"key\": [ \"TradeId\" ], \"maxGroupSize\": 4")),
            "UnusedMember",
            "paths[0].passes[0].maxGroupSize");

        Assert.Equal("paths[0].passes[0].maxGroupSize has no effect: a match.sharedRef pass always uses limits.maxGroupSize.", error.Message);
    }

    [Fact]
    public void Max_group_size_on_another_pass_is_not_flagged()
    {
        Assert.Empty(Compile(Build(passes: Pass("match.naturalKey", "\"key\": [ \"TradeId\" ], \"maxGroupSize\": 4"))).Diagnostics);
    }

    [Fact]
    public void A_diff_entry_for_a_field_that_is_not_compared_is_an_error()
    {
        var error = Closed(
            version => Build(
                version,
                fields: string.Join(", ", KeyField, Field("Book", "Symbol", "Identity"), Field("Amount", "Decimal", "Economic", 2)),
                identify: [KeyRule, Symbol("Ref", "Book")],
                diffFields: "\"Book\": { }"),
            "UncomparedField",
            "paths[0].diff.fields.Book");

        Assert.Equal("paths[0].diff.fields.Book is for a Identity field. The engine compares only Key and Economic fields, so this entry is never used.", error.Message);
    }

    [Fact]
    public void A_diff_entry_for_an_undeclared_field_was_already_an_error_in_both_versions()
    {
        foreach (var version in new[] { 1, 2 })
            Assert.Contains(Refusal(Build(version, diffFields: "\"Nope\": { }")), error => error.Code == "UnknownField");
    }

    [Fact]
    public void A_number_where_text_is_read_is_a_named_error_in_version_two_and_the_raw_exception_in_version_one()
    {
        string Text(int version) => Build(version, fields: "{ \"name\": 5, \"type\": \"Symbol\", \"role\": \"Key\" }");

        Assert.Throws<InvalidOperationException>(() => ProfileDocument.Parse(Text(1)));
        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Text(2))).Errors);
        Assert.Equal("WrongType", error.Code);
        Assert.StartsWith("fields[0].name: the reader cannot use this value.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_where_a_whole_number_is_read_is_a_named_error_in_version_two_and_the_raw_exception_in_version_one()
    {
        string Text(int version) => Build(version, diffFields: "\"Amount\": { \"tolerance\": { \"days\": \"3\" } }");

        Assert.Throws<InvalidOperationException>(() => ProfileDocument.Parse(Text(1)));
        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Text(2))).Errors);
        Assert.Equal("WrongType", error.Code);
        Assert.StartsWith("paths[0].diff.fields.Amount.tolerance.days: the reader cannot use this value.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_that_is_not_a_list_is_a_named_error_in_version_two_and_the_raw_exception_in_version_one()
    {
        string Text(int version) => Build(version).Replace("\"fields\": [ " + DefaultFields + " ]", "\"fields\": 5", StringComparison.Ordinal);

        Assert.Throws<InvalidOperationException>(() => ProfileDocument.Parse(Text(1)));
        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Text(2))).Errors);
        Assert.Equal("WrongType", error.Code);
        Assert.StartsWith("fields: the reader cannot use this value.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_repeated_in_a_table_with_different_values_is_a_named_error_in_version_two_and_the_raw_exception_in_version_one()
    {
        string Text(int version) => Build(version, identify: [KeyRule, "{ \"rule\": \"symbol.map\", \"from\": \"Ref\", \"to\": \"TradeId\", \"map\": { \"A\": \"1\", \"A\": \"2\" } }"]);

        Assert.Throws<ArgumentException>(() => ProfileDocument.Parse(Text(1)));
        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Text(2))).Errors);
        Assert.Equal("RepeatedMember", error.Code);
        Assert.StartsWith("normalization.left.identify[1].map.A: a name appears twice in one object with different values.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_member_the_reader_needs_is_a_named_error_in_version_two_and_the_raw_exception_in_version_one()
    {
        string Text(int version) => Build(version, fields: "{ \"type\": \"Symbol\", \"role\": \"Key\" }");

        Assert.Throws<KeyNotFoundException>(() => ProfileDocument.Parse(Text(1)));
        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Text(2))).Errors);
        Assert.Equal("MissingParameter", error.Code);
        Assert.StartsWith("fields[0]: a member the reader needs is missing.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Errors_come_in_the_order_of_the_profile_text()
    {
        var errors = Refusal(Build(
            fields: string.Join(", ", KeyField, "{ \"name\": \"Amount\", \"type\": \"Decimal\", \"role\": \"Economic\", \"scale\": 2, \"scales\": 3 }"),
            diffFields: "\"Amount\": { \"tolerence\": { } }"));

        Assert.Equal(["fields[1].scales", "paths[0].diff.fields.Amount.tolerence"], errors.Select(error => error.Message[..error.Message.IndexOf(':', StringComparison.Ordinal)]), StringComparer.Ordinal);
    }

    [Fact]
    public void A_version_one_profile_with_a_silent_member_compiles_and_reports_it_as_a_diagnostic_only()
    {
        var compiled = Compile(Build(1, passes: Pass("match.sharedRef", "\"key\": [ \"TradeId\" ], \"maxGroupSize\": 4")));

        Assert.Equal("UnusedMember", Assert.Single(compiled.Diagnostics).Code, StringComparer.Ordinal);
    }

    private sealed class CustomCopy(string to) : Rules.INormalizationRule
    {
        public string RuleId => "custom.copy";

        public Rules.RulePhase Phase => Rules.RulePhase.Identify;

        public IReadOnlyList<FieldId> Reads { get; } = [];

        public IReadOnlyList<FieldId> Writes => [new FieldId(to)];

        public void Apply(ref Rules.RowContext row) => row = row with { };
    }
}
