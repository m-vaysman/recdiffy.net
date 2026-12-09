using System.Globalization;
using System.Numerics;

namespace RecDiffy.Rules;

// decimal.parse and decimal.scale. Reads a raw number in the side's culture, converts it by the factor the profile declares
// (decimal.parse has none), and fits the exact result to the field's scale with SourceNumberTarget (product issue 73): rounded with the
// profile midpoint in format version 1, refused when a non-zero digit lies beyond the scale in format version 2. The factor
// comes before the fit, so 0.1 thousand at scale 0 is 100 and 12345 at 0.001 and scale 2 is refused. The source cell is read
// once, whatever the format version.
internal sealed class SourceDecimalRule(string ruleId, string from, decimal? factor, SourceNumberTarget target, NumberFormatInfo format) : INormalizationRule
{
    // Spelled once. The required-argument list, the lookups, the rule id, and the error text all read these,
    // so a rename cannot leave a stale literal behind.
    private const string FROM = "from";
    private const string TO = "to";
    private const string FACTOR = "factor";
    private const string DECIMAL_SCALE = "decimal.scale";
    private const string INVALID_PARAMETER = "InvalidParameter";

    public static readonly IReadOnlyList<string> ScaleRequired = [FROM, TO, FACTOR];

    private static readonly BigInteger MaxMantissa = (BigInteger.One << 96) - 1;

    public string RuleId => ruleId;

    public RulePhase Phase => RulePhase.Parse;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new FieldId(target.To)];

    public static SourceDecimalRule Parse(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        return Build("decimal.parse", call, null, schema, settings);
    }

    public static SourceDecimalRule Scale(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        ProfileError[] shapeErrors = [.. ScaleRequired.Where(name => call.Strings.ContainsKey(name) is false).Select(name =>
            new ProfileError(INVALID_PARAMETER, $"{DECIMAL_SCALE} {name} must be a string or number, not a list or an object."))];
        if (shapeErrors.Length > 0)
            throw new ProfileCompileException(shapeErrors);

        var to = call.Strings[TO];
        var factorText = call.Strings[FACTOR];
        ProfileError[] errors = [.. TargetErrors(to, schema), .. FactorErrors(factorText)];
        return errors.Length == 0
            ? Build(DECIMAL_SCALE, call, ReadFactor(factorText) ?? 1m, schema, settings)
            : throw new ProfileCompileException(errors);
    }

    public void Apply(ref RowContext row) => row = Read(row);

    private static SourceDecimalRule Build(string ruleId, RuleCall call, decimal? factor, FieldSchema schema, RuleSettings settings)
    {
        var to = call.Strings[TO];
        return new SourceDecimalRule(
            ruleId,
            call.Strings[FROM],
            factor,
            new SourceNumberTarget(ruleId, to, schema.Scale(to), settings.Midpoint, settings.RefuseBeyondScale),
            settings.Culture.NumberFormat);
    }

    private RowContext Read(RowContext row)
    {
        var raw = row.Raw.TryGetValue(from, out var value) ? value : null;
        var rawText = InvariantText.Of(raw);
        var read = SourceNumbers.Read(raw, format);
        return read.Kind switch
        {
            SourceReadKind.Value => Converted(read.Number) switch
            {
                { } exact => target.Write(row, exact, rawText),
                null => target.Reject(row, "DecimalParse", rawText),
            },
            SourceReadKind.Blank => target.Blank(row, null),
            _ => target.Reject(row, read.Code, rawText),
        };
    }

    // decimal rounds a product it cannot hold exactly, half-even, before the profile midpoint is applied (#551). So the rule
    // multiplies only when the product is certain to be exact: the digits of the number times the digits of the factor, as
    // written, fit in decimal's 96 bits, and their decimal places add up to 28 or fewer. Anything else is a number RecDiffy
    // cannot hold, as a bad number is.
    private decimal? Converted(decimal number) =>
        factor switch
        {
            null => number,
            { } multiplier when FitsExactly(number, multiplier) => CheckedDecimal.Multiply(number, multiplier),
            _ => null,
        };

    private static bool FitsExactly(decimal number, decimal factor) =>
        number.Scale + factor.Scale <= 28 && Mantissa(number) * Mantissa(factor) <= MaxMantissa;

    // The unsigned 96-bit integer a decimal stores: 0.0050 is 50 at scale 4.
    private static BigInteger Mantissa(decimal value)
    {
        var bits = decimal.GetBits(value);
        return ((BigInteger)(uint)bits[2] << 64) | ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
    }

    private static IEnumerable<ProfileError> TargetErrors(string to, FieldSchema schema) =>
        schema.TryGet(to, out var field) && field.Type is not FieldType.Decimal
            ? [new ProfileError(INVALID_PARAMETER, $"{DECIMAL_SCALE} writes '{to}', a {field.Type} field. It writes only Decimal fields.")]
            : [];

    private static IEnumerable<ProfileError> FactorErrors(string text) =>
        ReadFactor(text) is null or 0m
            ? [new ProfileError(INVALID_PARAMETER, $"{DECIMAL_SCALE} factor \"{text}\" must be a nonzero invariant number such as \"1000\" or \"0.001\".")]
            : [];

    // Profile JSON is RecDiffy's own format, so the factor is read strictly invariant: a sign and a decimal point.
    private static decimal? ReadFactor(string text) =>
        decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
}
