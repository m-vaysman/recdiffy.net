using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// What a format version 2 profile says side.resolve's code, quantity and perspective arguments name on one side.
internal sealed record SideReadings(ReadSource Code, ReadSource Quantity, ReadSource Perspective);

// side.resolve. Decides the side from the direction code, the sign of the quantity and the asset class, and flips it when the
// perspective is the one named by invertWhen (product issue 73). What each argument reads is decided when the profile
// compiles: a format version 2 profile reads a listed source column from the source and nothing else, so a blank cell is blank,
// an unreadable one is diagnosed, and the field of the same name does not stand in. A name that is only a field is read as the
// field. An input that is not established, a field that holds nothing the source stated or a column the row lacks, is never
// read as an answer: when the side depends on it, Side is written as unknown. Format version 1 keeps its reading: the field's
// display text, then the source cell, and a quantity from the cell, then an earlier number, then zero.
internal sealed class SourceSideResolveRule(
    string codeName,
    string quantityName,
    string? invertWhen,
    string perspectiveName,
    string assetName,
    NumberFormatInfo format,
    SideReadings? readings) : INormalizationRule
{
    public string RuleId => "side.resolve";

    public RulePhase Phase => RulePhase.Derive;

    public IReadOnlyList<FieldId> Reads => [new(assetName)];

    public IReadOnlyList<FieldId> Writes => [new("Side")];

    public static SourceSideResolveRule Create(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        var code = call.Strings["code"];
        var quantity = call.Strings["quantity"];
        var perspective = call.Strings.GetValueOrDefault("perspective") ?? "Reporting_Perspective";
        return new SourceSideResolveRule(
            code,
            quantity,
            call.Strings.GetValueOrDefault("invertWhen"),
            perspective,
            call.Strings.GetValueOrDefault("asset") ?? TradeFields.AssetClass,
            settings.Culture.NumberFormat,
            settings.Columns is null
                ? null
                : new SideReadings(SourceInputs.Reading(settings, code, schema), SourceInputs.Reading(settings, quantity, schema), SourceInputs.Reading(settings, perspective, schema)));
    }

    public void Apply(ref RowContext row) =>
        row = readings is { } contract ? FromContract(row, contract) : FromEither(row);

    private RowContext FromContract(RowContext row, SideReadings contract) =>
        Resolve(
            row,
            SourceInputs.Text(row, contract.Code, codeName),
            SourceInputs.Number(row, contract.Quantity, quantityName, format),
            SourceInputs.Text(row, ReadSource.Field, assetName),
            invertWhen is null ? TextInput.Blank : SourceInputs.Text(row, contract.Perspective, perspectiveName));

    private RowContext FromEither(RowContext row) =>
        Resolve(
            row,
            Stated(SourceInputs.LegacyText(row, codeName, readings)),
            NumberInput.Of(SourceInputs.LegacyNumber(row, quantityName, format, readings)),
            Stated(row.Display(assetName)),
            invertWhen is null ? TextInput.Blank : Stated(SourceInputs.LegacyText(row, perspectiveName, readings)));

    private static TextInput Stated(string? text) => text is null ? TextInput.Blank : TextInput.Of(text);

    private RowContext Resolve(RowContext row, TextInput code, NumberInput quantity, TextInput asset, TextInput perspective) =>
        Settle(row, Flipped(Decide(code, quantity, asset), perspective), code.Text);

    private RowContext Settle(RowContext row, Verdict verdict, string? rawCode) =>
        verdict switch
        {
            Verdict.Valid valid => Write(row, valid.Side, rawCode),
            Verdict.Invalid invalid => row.Diagnose(invalid.Code, DiagnosticSeverity.Invalid, RuleId, "Side", rawCode),
            Verdict.Unknown unknown => Unknown(row, unknown),
            _ => throw new InvalidOperationException("Unknown verdict."),
        };

    private static Verdict Decide(TextInput code, NumberInput quantity, TextInput asset) =>
        code switch
        {
            { State: InputState.Unknown } => new Verdict.Unknown(code.Why),
            { State: InputState.Blank } => FromSign(quantity, asset),
            _ => FromCode(Map(code.Text), quantity, asset),
        };

    private static Verdict FromCode(string? side, NumberInput quantity, TextInput asset) =>
        side switch
        {
            null => FromSign(quantity, asset),
            "" => new Verdict.Invalid("UndeterminedSide"),
            "SELL" or "PAY_FIXED" => new Verdict.Valid(side),
            _ => CheckedAgainstSign(side, quantity),
        };

    private static Verdict CheckedAgainstSign(string side, NumberInput quantity) =>
        quantity switch
        {
            { State: InputState.Unknown } => Cause(quantity),
            { Number: < 0 } => new Verdict.Invalid("SideSignConflict"),
            _ => new Verdict.Valid(side),
        };

    private static Verdict FromSign(NumberInput quantity, TextInput asset) =>
        quantity switch
        {
            { State: InputState.Unknown } => Cause(quantity),
            { Number: 0 } => new Verdict.Invalid("UndeterminedSide"),
            _ => asset switch
            {
                { State: InputState.Unknown } => new Verdict.Unknown(asset.Why),
                _ => new Verdict.Valid(Signed(quantity.Number, asset.Text is "Swap")),
            },
        };

    private static Verdict Cause(NumberInput quantity) => new Verdict.Unknown(quantity.Why, quantity.Refusal, quantity.RawText);

    private static string Signed(decimal quantity, bool swap) =>
        (quantity < 0, swap) switch
        {
            (true, true) => "PAY_FIXED",
            (true, false) => "SELL",
            (false, true) => "REC_FIXED",
            (false, false) => "BUY",
        };

    private Verdict Flipped(Verdict verdict, TextInput perspective) =>
        verdict switch
        {
            Verdict.Valid valid when invertWhen is not null => perspective switch
            {
                { State: InputState.Unknown } => new Verdict.Unknown(perspective.Why),
                _ => new Verdict.Valid(string.Equals(perspective.Text, invertWhen, StringComparison.Ordinal) ? Invert(valid.Side) : valid.Side),
            },
            _ => verdict,
        };

    private static string? Map(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        null or "" => null,
        "B" or "BOT" or "BUY" => "BUY",
        "S" or "SLD" or "SELL" => "SELL",
        "P" or "PAY" or "PAYFIXED" or "PAY_FIXED" => "PAY_FIXED",
        "R" or "REC" or "RECEIVEFIXED" or "REC_FIXED" => "REC_FIXED",
        _ => "",
    };

    private static string Invert(string side) => side switch
    {
        "BUY" => "SELL",
        "SELL" => "BUY",
        "PAY_FIXED" => "REC_FIXED",
        "REC_FIXED" => "PAY_FIXED",
        var other => other,
    };

    private RowContext Write(RowContext row, string side, string? raw)
    {
        var (pool, id) = row.Pool.InternSymbol(side);
        return row.WithPool(pool).Write("Side", CanonicalCell.FromInterned(FieldType.Symbol, id), RuleId, raw, side);
    }

    private RowContext Unknown(RowContext row, Verdict.Unknown unknown)
    {
        var written = row.Write("Side", CanonicalCell.Null(FieldType.Symbol, unknown.Why), RuleId, unknown.RawText, null);
        return unknown.Refusal is { } code ? written.Diagnose(code, DiagnosticSeverity.Invalid, RuleId, "Side", unknown.RawText) : written;
    }

    private abstract record Verdict
    {
        public sealed record Valid(string Side) : Verdict;

        public sealed record Invalid(string Code) : Verdict;

        public sealed record Unknown(EmptyReason Why, string? Refusal = null, string? RawText = null) : Verdict;
    }
}
