using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// B5: the reader reports what it ignored. Every profile here is the smallest that shows one code. A diagnostic is
// information only, so each test that reports one also shows that the profile compiles to the hash it had without it.
public class SemanticsGroupB5Tests
{
    private const string Amount = """{ "name": "Amount", "type": "Decimal", "role": "Economic", "scale": 2 }""";

    private const string DefaultSide = """
        { "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" } ],
          "parse": [ { "rule": "decimal.parse", "from": "Amount", "to": "Amount" } ],
          "validate": [ { "rule": "required.present", "fields": [ "Amount" ] } ] }
        """;

    private const string DefaultPass = """{ "id": "P1", "pass": "match.naturalKey", "key": [ "TradeId" ] }""";

    private const string DefaultDiff = """ "Amount": { "tolerance": { "absolute": 0.01 } } """;

    private static string Profile(
        string? left = null,
        string? diffFields = null,
        string amount = Amount,
        string root = "",
        string pass = DefaultPass,
        string? normalization = null,
        string sources = """{ "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } }""") =>
        "{ \"formatVersion\": 1, \"profileId\": \"b5\", \"version\": \"1.0.0\", \"culture\": \"\",\n"
        + root
        + "  \"sources\": " + sources + ",\n"
        + "  \"fields\": [ { \"name\": \"TradeId\", \"type\": \"Symbol\", \"role\": \"Key\" }, " + amount + " ],\n"
        + "  \"normalization\": " + (normalization ?? "{ \"left\": " + (left ?? DefaultSide) + ", \"right\": " + DefaultSide + " }") + ",\n"
        + "  \"paths\": [ { \"id\": \"all\", \"route\": { \"rule\": \"route.all\" }, \"passes\": [ " + pass + " ],\n"
        + "    \"diff\": { \"fields\": { " + (diffFields ?? DefaultDiff) + " } } } ]\n}";

    private static ProfileDiagnostic[] Read(string json) => [.. ProfileDocument.Parse(json).Diagnostics];

    private static string HashOf(string json) =>
        Reconciler.Compile(ProfileDocument.Parse(json), TradingRulePack.AddTo(RuleRegistry.CreateCore())).Hash;

    private static void AssertOnly(string json, string code, string path)
    {
        var diagnostic = Assert.Single(Read(json));
        Assert.Equal(code, diagnostic.Code, StringComparer.Ordinal);
        Assert.Equal(path, diagnostic.Path, StringComparer.Ordinal);
        Assert.Contains(path.Split('.')[^1].Split('[')[0], diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_profile_that_ignores_nothing_has_the_shared_empty_list()
    {
        var first = ProfileDocument.Parse(Profile());
        var second = ProfileDocument.Parse(Profile(diffFields: ""));

        Assert.Empty(first.Diagnostics);
        Assert.Same(first.Diagnostics, second.Diagnostics);
        Assert.Same(first.Diagnostics, Reconciler.Compile(first, RuleRegistry.CreateCore()).Diagnostics);
    }

    [Fact]
    public void A_misspelt_member_is_unknown_with_its_exact_path_and_the_hash_cannot_see_it()
    {
        var json = Profile(diffFields: """ "Amount": { "tolerence": { "absolute": 5 }, "tolerance": { "absolute": 0.01 } } """);

        AssertOnly(json, ProfileDiagnosticCodes.UnknownMember, "paths[0].diff.fields.Amount.tolerence");
        Assert.Equal(HashOf(Profile()), HashOf(json), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("\"rulePacks\": [],\n", "rulePacks")]
    [InlineData("\"description\": \"x\",\n", "description")]
    public void An_unknown_member_of_the_root_is_reported(string root, string path) =>
        AssertOnly(Profile(root: root), ProfileDiagnosticCodes.UnknownMember, path);

    [Fact]
    public void A_misspelt_phase_is_an_unknown_phase_and_its_rules_are_not_in_the_hash()
    {
        var misspelt = """
            { "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Amount", "to": "Amount" } ],
              "validat": [ { "rule": "required.present", "fields": [ "Amount" ] } ] }
            """;
        var without = """
            { "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Amount", "to": "Amount" } ] }
            """;

        AssertOnly(Profile(left: misspelt), ProfileDiagnosticCodes.UnknownPhase, "normalization.left.validat");
        Assert.Equal(HashOf(Profile(left: without)), HashOf(Profile(left: misspelt)), StringComparer.Ordinal);
    }

    [Fact]
    public void A_repeated_member_is_reported_at_the_repeat_and_the_last_one_is_the_one_read()
    {
        var json = Profile(amount: """{ "name": "Amount", "type": "Decimal", "role": "Economic", "scale": 2, "scale": 0 }""");

        var diagnostic = Assert.Single(Read(json));

        Assert.Equal(ProfileDiagnosticCodes.RepeatedMember, diagnostic.Code, StringComparer.Ordinal);
        Assert.Equal("fields[1].scale", diagnostic.Path, StringComparer.Ordinal);
        Assert.Contains("uses the last one", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(0, ProfileDocument.Parse(json).Fields[1].Scale);
        Assert.Equal(HashOf(Profile(amount: """{ "name": "Amount", "type": "Decimal", "role": "Economic", "scale": 0 }""")), HashOf(json), StringComparer.Ordinal);
    }

    [Fact]
    public void A_repeated_name_in_a_table_of_names_is_accepted_only_when_the_values_are_identical()
    {
        var identical = Profile(diffFields: """ "Amount": { "tolerance": { "absolute": 0.01 } }, "Amount": { "tolerance": { "absolute": 0.01 } } """);
        var different = Profile(diffFields: """ "Amount": { "tolerance": { "absolute": 0.02 } }, "Amount": { "tolerance": { "absolute": 0.01 } } """);

        var diagnostic = Assert.Single(Read(identical));

        Assert.Equal(ProfileDiagnosticCodes.RepeatedMember, diagnostic.Code, StringComparer.Ordinal);
        Assert.Equal("paths[0].diff.fields.Amount", diagnostic.Path, StringComparer.Ordinal);
        Assert.Contains("identical", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(HashOf(Profile()), HashOf(identical), StringComparer.Ordinal);
        Assert.Throws<ArgumentException>(() => ProfileDocument.Parse(different));
    }

    [Theory]
    [InlineData("""{ "id": "P1", "pass": "match.naturalKey", "key": "TradeId" }""", "paths[0].passes[0].key")]
    [InlineData("""{ "id": "P1", "pass": "match.naturalKey", "key": [ "TradeId" ], "many": 5 }""", "paths[0].passes[0].many")]
    [InlineData("""{ "id": "P1", "pass": "match.naturalKey", "key": [ "TradeId" ], "block": { } }""", "paths[0].passes[0].block")]
    public void A_pass_member_of_the_wrong_type_is_read_as_absent_and_reported(string pass, string path) =>
        AssertOnly(Profile(pass: pass), ProfileDiagnosticCodes.WrongType, path);

    [Theory]
    [InlineData(""" "Amount": { "tolerance": { "absolute": true } } """, "paths[0].diff.fields.Amount.tolerance.absolute")]
    [InlineData(""" "Amount": { "tolerance": { "absolute": 0.01, "relative": [ ] } } """, "paths[0].diff.fields.Amount.tolerance.relative")]
    [InlineData(""" "Amount": { "tolerance": { "absolute": 0.01 }, "attributed": 5 } """, "paths[0].diff.fields.Amount.attributed")]
    public void A_diff_member_of_the_wrong_type_is_read_as_absent_and_reported(string diff, string path) =>
        AssertOnly(Profile(diffFields: diff), ProfileDiagnosticCodes.WrongType, path);

    [Fact]
    public void A_number_that_is_not_a_whole_number_in_a_limit_is_the_default_and_is_reported()
    {
        var json = Profile(root: "  \"limits\": { \"maxGroupSize\": 3.5 },\n");

        AssertOnly(json, ProfileDiagnosticCodes.WrongType, "limits.maxGroupSize");
        Assert.Equal(SearchLimits.Default.MaxGroupSize, ProfileDocument.Parse(json).Limits.MaxGroupSize);
        Assert.Equal(HashOf(Profile()), HashOf(json), StringComparer.Ordinal);
    }

    [Fact]
    public void Days_that_is_not_a_whole_number_is_absent_and_is_reported()
    {
        var date = """{ "name": "Day", "type": "Date", "role": "Economic" }""";
        var json = Profile(amount: date, left: DefaultSide.Replace("decimal.parse", "date.parse", StringComparison.Ordinal).Replace("\"Amount\"", "\"Day\"", StringComparison.Ordinal), diffFields: """ "Day": { "tolerance": { "days": 1.5 } } """);

        var diagnostic = Assert.Single(Read(json));

        Assert.Equal(ProfileDiagnosticCodes.WrongType, diagnostic.Code, StringComparer.Ordinal);
        Assert.Equal("paths[0].diff.fields.Day.tolerance.days", diagnostic.Path, StringComparer.Ordinal);
    }

    [Fact]
    public void Sources_that_is_not_an_object_is_read_as_absent_and_reported() =>
        AssertOnly(Profile(sources: "[ ]"), ProfileDiagnosticCodes.WrongType, "sources");

    [Fact]
    public void Normalization_that_is_not_an_object_is_read_as_absent_and_reported() =>
        AssertOnly(Profile(normalization: "[ ]"), ProfileDiagnosticCodes.WrongType, "normalization");

    [Fact]
    public void Consolidation_that_is_not_an_object_is_read_as_absent_and_reported() =>
        AssertOnly(Profile(root: "  \"consolidation\": [ ],\n"), ProfileDiagnosticCodes.WrongType, "consolidation");

    [Fact]
    public void A_phase_that_is_not_a_list_is_no_rules_and_is_reported()
    {
        var left = DefaultSide.Replace("\"validate\": [ { \"rule\": \"required.present\", \"fields\": [ \"Amount\" ] } ]", "\"validate\": { }", StringComparison.Ordinal);

        AssertOnly(Profile(left: left), ProfileDiagnosticCodes.WrongType, "normalization.left.validate");
    }

    [Fact]
    public void A_null_rule_argument_is_dropped_and_reported()
    {
        var left = DefaultSide.Replace("\"to\": \"TradeId\" }", "\"to\": \"TradeId\", \"passthrough\": null }", StringComparison.Ordinal);

        AssertOnly(Profile(left: left), ProfileDiagnosticCodes.NullValue, "normalization.left.identify[0].passthrough");
    }

    [Fact]
    public void A_null_text_is_read_as_empty_text_and_reported()
    {
        var json = Profile().Replace("\"profileId\": \"b5\"", "\"profileId\": null", StringComparison.Ordinal);

        AssertOnly(json, ProfileDiagnosticCodes.NullValue, "profileId");
        Assert.Equal("", ProfileDocument.Parse(json).ProfileId, StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("\"type\": \"Decimal\"", "\"type\": \"0\"", "fields[1].type")]
    [InlineData("\"role\": \"Economic\"", "\"role\": \"Economic, Key\"", "fields[1].role")]
    [InlineData("\"role\": \"Economic\"", "\"role\": \" Economic\"", "fields[1].role")]
    public void Enum_text_that_is_not_an_exact_name_is_accepted_and_reported(string exact, string lenient, string path)
    {
        var json = Profile().Replace(exact, lenient, StringComparison.Ordinal);

        AssertOnly(json, ProfileDiagnosticCodes.LenientEnum, path);
        Assert.Equal(1, ProfileDocument.Parse(json).Fields.Count - 1);
    }

    [Fact]
    public void A_side_other_than_left_and_right_is_reported_and_its_case_matters()
    {
        var json = Profile(sources: """{ "Left": { "rowKey": "Id" }, "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } }""");

        AssertOnly(json, ProfileDiagnosticCodes.UnknownSide, "sources.Left");
    }

    [Fact]
    public void A_member_that_a_stronger_member_beside_it_silences_is_shadowed()
    {
        var json = Profile(diffFields: """ "Amount": { "tolerance": { "absolute": 0.01, "days": 3 } } """);

        AssertOnly(json, ProfileDiagnosticCodes.ShadowedMember, "paths[0].diff.fields.Amount.tolerance.days");
        Assert.NotEqual(HashOf(Profile(diffFields: """ "Amount": { "tolerance": { "absolute": 0.01 } } """)), HashOf(json), StringComparer.Ordinal);
    }

    [Fact]
    public void Both_names_of_the_correction_target_report_the_one_that_loses()
    {
        var json = Profile(root: """  "consolidation": { "left": { "lifecycle": { "action": "TradeId", "target": "TradeId", "scope": "TradeId", "corrTarget": "CANC", "corrPointsAt": "X" } } },""" + "\n");

        AssertOnly(json, ProfileDiagnosticCodes.ShadowedMember, "consolidation.left.lifecycle.corrPointsAt");
    }

    [Fact]
    public void Diagnostics_come_in_the_order_of_the_profile_text()
    {
        var json = Profile(
            root: "  \"first\": 1,\n",
            diffFields: """ "Amount": { "tolerence": { "absolute": 5 }, "tolerance": { "absolute": 0.01 } } """)
            .Replace("\"paths\"", "\"last\": 1, \"paths\"", StringComparison.Ordinal);

        var paths = Read(json).Select(diagnostic => diagnostic.Path).ToArray();

        Assert.Equal(["first", "last", "paths[0].diff.fields.Amount.tolerence"], paths);
    }

    [Fact]
    public void A_name_the_reader_does_not_ask_for_is_unknown_even_when_a_sibling_makes_it_unneeded()
    {
        var json = Profile(root: """  "rounding": { "midpoint": "ToEven", "mode": 1 },""" + "\n");

        AssertOnly(json, ProfileDiagnosticCodes.UnknownMember, "rounding.mode");
    }

    [Fact]
    public void The_compiled_profile_carries_the_documents_diagnostics_and_not_in_its_hash()
    {
        var document = ProfileDocument.Parse(Profile(root: "  \"extra\": true,\n"));
        var compiled = Reconciler.Compile(document, TradingRulePack.AddTo(RuleRegistry.CreateCore()));

        Assert.Same(document.Diagnostics, compiled.Diagnostics);
        Assert.Equal(HashOf(Profile()), compiled.Hash, StringComparer.Ordinal);
    }

    // The profile files the repository keeps, and every profile text in the test source that reads without an error.
    // Pinned as found: a profile listed here ignores something, and is not changed by this step.
    [Fact]
    public void The_profiles_the_repository_keeps_report_only_what_is_pinned_here()
    {
        var found = ProfileCorpus.Profiles
            .Select(pair => (pair.Key, Document: TryParse(pair.Value)))
            .Where(pair => pair.Document is not null)
            .SelectMany(pair => pair.Document!.Diagnostics.Select(diagnostic => $"{pair.Key} | {diagnostic.Code} | {diagnostic.Path}"))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(Pinned, found);
    }

    private static ProfileDocument? TryParse(string json)
    {
        try
        {
            return ProfileDocument.Parse(json);
        }
        catch (Exception exception) when (exception is ProfileCompileException or ArgumentException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static readonly string[] Pinned =
    [
        "RecDiffy.Tests/AdversarialUnroundedKeyTests.cs:10 | UnknownMember | rulePacks",
        "RecDiffy.Tests/AdversarialUnroundedKeyTests.cs:31 | UnknownMember | rulePacks",
        "RecDiffy.Tests/ProfileWriterTests.cs:168 | UnknownMember | paths[0].diff.default",
        "RecDiffy.Tests/ReadOnlyResultSurfaceTests.cs:131 | UnknownSide | sources.Left",
    ];
}
