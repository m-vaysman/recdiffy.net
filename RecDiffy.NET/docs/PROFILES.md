# Profile reference

A profile tells RecDiffy how to read two sources, which rows belong together, and how to compare them. This reference lists every section and option, its default, and every error and diagnostic code, with what to do about each.

It describes the code on `dev`. The parser is [ProfileParser.cs](../src/RecDiffy/Profile/ProfileParser.cs), the checks are in [ProfileCompiler.cs](../src/RecDiffy/Profile/ProfileCompiler.cs) and [ProfileValidation.cs](../src/RecDiffy/Profile/ProfileValidation.cs), and the rules are registered in [RuleRegistry.cs](../src/RecDiffy/RuleRegistry.cs) and [TradingRulePack.cs](../src/RecDiffy.RulePacks.Trading/TradingRulePack.cs). For what a result means, see [RESULTS.md](RESULTS.md).

## Contents

- [Write, check and compile a profile](#write-check-and-compile-a-profile)
- [The shape of a profile](#the-shape-of-a-profile)
- [Top-level settings](#top-level-settings)
- [`sources`: row keys and reading](#sources-row-keys-and-reading)
- [`fields`: the canonical schema](#fields-the-canonical-schema)
- [`normalization`: from raw cells to fields](#normalization-from-raw-cells-to-fields)
- [Conditions](#conditions)
- [`consolidation`: lifecycles and packages](#consolidation-lifecycles-and-packages)
- [`paths`: routes, passes and comparison](#paths-routes-passes-and-comparison)
- [Attributions](#attributions)
- [`limits`: search limits](#limits-search-limits)
- [The profile hash](#the-profile-hash)
- [Compile errors](#compile-errors)
- [Run diagnostics](#run-diagnostics)
- [Troubleshooting](#troubleshooting)
- [Known gaps](#known-gaps)

## Write, check and compile a profile

You can write a profile as JSON or build it in code. Either way, compile it once and reuse the compiled profile for every run.

```csharp
var registry = TradingRulePack.AddTo(RuleRegistry.CreateCore()); // or RuleRegistry.CreateCore() without the trading pack
var profile = Reconciler.Compile(ProfileDocument.Parse(json), registry);
```

- **`ProfileDocument.Parse(json)`** reads the JSON. It throws `ProfileCompileException` at the first problem it can't read past, such as an unknown type name, or listing every missing required key.
- **`Reconciler.Compile(document, registry)`** checks the whole profile against the rules in the registry. It collects every problem it finds and throws one `ProfileCompileException`. Its `Errors` list holds a `ProfileError(Code, Message)` for each. When two fields share a name, it stops early and reports only `DuplicateField`, with any `UnsupportedFormat` or scale errors.
- **`ProfileBuilder`** builds the same document in code. `Build()` runs the structural checks only. `Build(registry)` also compiles, when the structural checks pass. Each problem comes back as a `ProfileProblem` with a `Location` such as `paths[trades].passes[P2].key[0]`. See [BuiltProfile.cs](../src/RecDiffy.Samples/BuiltProfile.cs).
- **`ProfileCheck.AgainstHeaders(document, leftHeaders, rightHeaders)`** lists the source columns the profile reads that a file doesn't have, with the closest header as a suggestion. Pass `TradingColumns.Parameters` as the last argument when the profile uses the trading pack. It checks a file's headers before any row is read.
- **`document.ToJson()`** writes a document back to JSON.

Four things fail outside these rules:

- **A missing nested key** throws `KeyNotFoundException`: a field without `name`, `type` or `role`, a path without `id`, `route` or `route.rule`, a pass without `id` or `pass`, a rule call without `rule`, or a condition without `field`.
- **A JSON value of the wrong type** throws `InvalidOperationException` from System.Text.Json, not `ProfileCompileException`. For example, `"scale": "2"` fails this way, because `scale` must be a number.
- **An unknown key is ignored.** Keys are case-sensitive, so a misspelled key such as `"tolerence"` is silently dropped and its default applies.
- **A `date.parse` format without a year** stops compile at once, with only that `InvalidParameter` error. It is thrown even from `ProfileBuilder.Build(registry)`, which otherwise returns its problems.

Complete, runnable profiles are in [FirstReconciliation.cs](../src/RecDiffy.Samples/FirstReconciliation.cs) (warehouse, core rules only), [TradingReference.cs](../src/RecDiffy.Samples/TradingReference.cs) (trading pack and reference data) and [ResultReading.cs](../src/RecDiffy.Samples/ResultReading.cs). The sample program checks each result and returns 0 only when all of them hold. CI runs it on every pull request, from the projects and from the packed packages.

## The shape of a profile

Every section and key, with placeholder values. Only `formatVersion`, `profileId`, `version`, `fields` and `paths` are required.

```json
{
  "formatVersion": 1,
  "profileId": "trades",
  "version": "1.0.0",
  "rounding": { "midpoint": "ToEven" },
  "culture": "en-US",
  "strictDateFormats": true,
  "sources": {
    "left":  { "rowKey": "TradeId", "culture": "de-DE", "strictDateFormats": true },
    "right": { "rowKey": "Ref" }
  },
  "fields": [
    { "name": "Quantity", "type": "Decimal", "role": "Economic", "scale": 0 }
  ],
  "normalization": {
    "left":  { "identify": [], "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ], "derive": [], "validate": [] },
    "right": { "identify": [], "parse": [], "derive": [], "validate": [] }
  },
  "consolidation": {
    "left": {
      "lifecycle": { "action": "EventAction", "target": "EventTarget", "scope": "Counterparty", "corrTarget": "CANC" },
      "packages": [ { "link": "Parent_Link_ID", "role": "Leg_Structure", "requiredRoles": [], "aggregate": {} } ]
    }
  },
  "paths": [
    {
      "id": "all",
      "route": { "rule": "route.all" },
      "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": ["Quantity"] } ],
      "diff": { "fields": { "Quantity": { "tolerance": { "absolute": 1 } } } }
    }
  ],
  "limits": { "maxGroupSize": 8, "maxBlockItems": 24, "maxTargetsPerComponent": 8, "maxNodesPerTarget": 250000 }
}
```

The sides are always named `left` and `right`. A run reads only those two names.

## Top-level settings

| Key | Required | Default | What it does |
|---|---|---|---|
| `formatVersion` | Yes | | `1`, or `2` for a [strict profile](#format-version-2). Anything else is `UnsupportedFormat`. |
| `profileId` | Yes | | Your name for the profile. |
| `version` | Yes | | Your version of the profile. |
| `rounding.midpoint` | No | `ToEven` | How a value exactly halfway is rounded: `ToEven` or `AwayFromZero`. It applies to every rounding to a field's scale. |
| `culture` | No | The server's culture, read once at compile | The culture both sides' text is read with, unless a side declares its own. `""` is the invariant culture. |
| `strictDateFormats` | No | `true` | When true, `/` and `:` in a date format mean exactly those characters. When false, they also match the culture's separators, as .NET does. |
| `sources` | No | Row ordinals as keys | Each side's row key and reading. See [`sources`](#sources-row-keys-and-reading). |
| `fields` | Yes | | The canonical fields. See [`fields`](#fields-the-canonical-schema). |
| `normalization` | No | No rules | The rules for each side. See [`normalization`](#normalization-from-raw-cells-to-fields). |
| `consolidation` | No | None | Lifecycle collapse and packages, per side. See [`consolidation`](#consolidation-lifecycles-and-packages). |
| `paths` | Yes | | At least one path. See [`paths`](#paths-routes-passes-and-comparison). |
| `limits` | No | See [`limits`](#limits-search-limits) | Bounds on the group search. |

The [README](../../README.md#declare-how-each-file-is-read) explains culture resolution with examples. The tests are in [DeclaredCultureTests.cs](../src/RecDiffy.Tests/DeclaredCultureTests.cs) and [StrictDateFormatTests.cs](../src/RecDiffy.Tests/StrictDateFormatTests.cs).

## `sources`: row keys and reading

| Key | Default | What it does |
|---|---|---|
| `rowKey` | None | The source column that identifies a row. Without it, the row's position in the source is its key. |
| `culture` | The run's `culture` | This side's culture. It overrides the run's. |
| `strictDateFormats` | The run's setting | This side's date strictness. It overrides the run's. |
| `columns` | Not declared | The source columns this side reads, as a list of names. When present, even empty, every column this side's `rowKey`, rule `from` parameters (and `code`, `quantity` and `perspective` of `side.resolve`, `perspective` of `cash.toPerspective`) and rule `when` fields name must be a declared field or listed here, or compile fails with `UnknownColumn`. A diff `applicableWhen` or tolerance `when` is held on both sides, so it is checked only when both sides declare `columns`, and its name must be a declared field or listed on at least one side. Blank or repeated entries are `InvalidParameter`. |

- **Declared columns are also checked against the input.** When a side declares `columns`, a reader input (`RecordSources.FromDataReader`) that lacks one is refused before any data row is read: `Reconciler.Run` and `RunAsync` throw `SourceInputException`, not `ProfileCompileException`, with one `InputError` of code `MissingColumn` per missing column, in declared order, for example `The left input lacks column 'Asset', which sources.left.columns declares.` Headers compare ordinally. Extra, unlisted columns are accepted. A reader that exposes no headers (an empty file) is not checked. Object sources (`FromObjects`, sync or async) have no header. Under format version 1 they are not checked. Under format version 2 the run reads the cells of the first row, which every row of one source shares, and refuses a declared column that is not there with the same `SourceInputException`, the same `MissingColumn` code and the same message, for both sides at once. A source with no rows has no columns to check. `ProfileCheck.AgainstHeaders` reports the same columns, at `sources.<side>.columns[<index>]`. The list is part of the profile hash when present.
- **A blank row key** quarantines the row with `MissingKey`. The key is trimmed, and a number in it is written as invariant text.
- **Two rows with one key** on the same side are collapsed when they are identical, with a `DuplicateRowCollapsed` warning. When they differ, both are quarantined with `DuplicateConflict`. Decimal cells count as identical by value, so `100m` and `100.00m` are the same.
- **`result.Run.Reading`** records each side's culture, its separators, where it came from, and whether dates were strict.

## `fields`: the canonical schema

Each field has a `name`, a `type`, a `role` and an optional `scale`. Type and role names are case-sensitive: `Decimal` works, `decimal` is `InvalidParameter`.

| Key | Default | What it does |
|---|---|---|
| `name` | | The field's name. Names must be unique (`DuplicateField`). |
| `type` | | `Decimal`, `Date`, `Symbol`, `Identifier` or `Text`. |
| `role` | | `Key`, `Economic`, `Identity`, `Lifecycle`, `Package` or `Text`. |
| `scale` | `0` | Decimal places, from 0 to 28. Parsing, matching and comparison all round to it. |

**Types:**

| Type | Holds | As a match key | Compared by |
|---|---|---|---|
| `Decimal` | A decimal number | Fixed-point text at the field's scale, so `1.5` and `1.50` share a key at scale 2 | Value after rounding to scale, with tolerances |
| `Date` | A calendar date | `yyyy-MM-dd` | Days, with a `days` tolerance |
| `Symbol` | A short code, such as a SKU or a currency | The code | Ordinal text equality |
| `Identifier` | A value with a scheme and a scope, such as an ISIN | The scheme and the value, so two schemes never share a key | Ordinal equality of the value |
| `Text` | Free text | Not allowed (`TextKey`) | Ordinal text equality |

**Roles:**

| Role | Compared after matching | Can be a match key |
|---|---|---|
| `Key` | Yes | Yes |
| `Economic` | Yes | Yes |
| `Identity` | No | Yes |
| `Lifecycle` | No | Yes |
| `Package` | No | Yes |
| `Text` | No | No (`TextKey`) |

Only `Key` and `Economic` fields are compared. A tolerance on any other field is accepted and ignored.

## `normalization`: from raw cells to fields

Each side has four phases, which run in this order: `identify`, `parse`, `derive`, `validate`. Within a phase, rules run in the order listed. A side with no rules writes no fields.

Each entry is a rule call:

```json
{ "rule": "decimal.parse", "from": "Qty", "to": "Quantity", "when": { "field": "AssetClass", "equals": "Equity" } }
```

- **`rule`** is the registered name.
- **`when`** is optional. The rule runs only on rows where the condition holds. See [Conditions](#conditions).
- **Every other key is a parameter.** A string, number or boolean is read as text: `1.10` stays `1.10`, and `false` becomes `"false"`. An array is a list of strings. An object is a map of strings. A `null` is dropped.
- **`from`** names a source column. Column names compare ordinally.

Compile checks every rule call:

- **The rule is registered** (`UnknownRule`) and listed under its own phase (`WrongPhase`).
- **Its required parameters are present** (`MissingParameter`).
- **Every field it writes or reads is declared** (`UnknownField`).
- **A field it reads was written by an earlier rule** (`FieldReadBeforeWrite`).
- **No other rule already writes the same field** (`AmbiguousWrite`). Two writers are allowed when the second also reads the field, or when their `when` clauses exclude each other: the same field with different `equals` values, or `equals` and `notEquals` of the same value.

A call that fails a check is left out, and later rules can still write its field.

### What reaches a rule

Values arrive from a record source ([Intake/RecordSource](../src/RecDiffy/Intake/RecordSource)):

- **From a data reader:** whitespace becomes null, text is trimmed, a `DateTime` keeps only its date, integers become decimals, and `float` and `double` pass through unchanged so `decimal.parse` can reject them. Anything else becomes invariant text.
- **From objects:** each `SourceMap` binder stores what your lambda returns. `Text` binders trim.

### Core rules

`RuleRegistry.CreateCore()` registers these.

| Rule | Phase | Required | Optional | Writes |
|---|---|---|---|---|
| `decimal.parse` | `parse` | `from`, `to` | | `to`, a decimal rounded to its scale |
| `decimal.scale` | `parse` | `from`, `to`, `factor` | | `to`, a decimal rounded to its scale |
| `date.parse` | `parse` | `from`, `to` | `formats` (list), `formatBy` (field) | `to`, a date |
| `symbol.map` | `identify` | `from`, `to` | `map` (object), `passthrough` (default `true`) | `to`, a symbol |
| `identifier.map` | `identify` | `from`, `to`, `scheme` | `scope` (default `""`) | `to`, an identifier |
| `text.copy` | `identify` | `from`, `to` | | `to`, text |
| `text.regex` | `identify` | `from`, `to`, `pattern`, `replacement` | `ignoreCase` (default `false`), `case` (`upper` or `lower`), `passthrough` (default `true`) | `to`, a symbol or text |
| `required.present` | `validate` | `fields` (list) | | Nothing. It reads each listed field. |

- **`decimal.parse`** reads text in the side's culture. A thousands separator must sit where the culture puts it, so `1,5` on an en-US side is `DecimalParse`, not 15. A blank cell is null with no diagnostic. A `float` or `double` is `FloatValue`. Tests: [CultureDecimalRuleTests.cs](../src/RecDiffy.Tests/CultureDecimalRuleTests.cs), [DecimalParseGroupingTests.cs](../src/RecDiffy.Tests/DecimalParseGroupingTests.cs).
- **`decimal.scale`** is used instead of `decimal.parse` for a field. It reads the cell as `decimal.parse` does, multiplies the number by `factor`, then rounds to the `to` field's scale with the profile's midpoint rule; version 2 refuses the row instead when the product has a non-zero digit beyond that scale. The factor is applied before rounding, so `0.1` with factor `1000` at scale 0 is `100`. The factor does not change the field's scale. `factor` must be a nonzero invariant number such as `1000` or `0.001`, with an optional leading sign; a negative factor flips the sign. Otherwise compile fails with `InvalidParameter`. The product must be exact before it is rounded, because `decimal` would otherwise round it half-even first and the profile midpoint could go the wrong way. The limit is conservative: the number's digits times the factor's digits, as written, must fit in decimal's range (79,228,162,514,264,337,593,543,950,335), and their decimal places must add up to 28 or fewer. Any other row, including a product outside the decimal range, is `DecimalParse`. Ordinary amounts are far inside the limit: 15 digits times a 4-digit factor fits. Tests: [FactorDecimalRuleTests.cs](../src/RecDiffy.Tests/FactorDecimalRuleTests.cs), [FactorDecimalProfileTests.cs](../src/RecDiffy.Tests/FactorDecimalProfileTests.cs).
- **`date.parse`** reads text only with a format that includes a year. Give the formats in `formats`, or name a field in `formatBy` whose value is a counterparty code, and the format comes from `ReferenceDataSet.DateFormatByCode`. With `formatBy`, `formats` is ignored, and when the row's party is missing or has no format, every value is `DateParse`, blanks and typed dates included. A `DateOnly` or `DateTime` value is read directly, and a `double` is read as an Excel date serial. With no format, any text is `DateParse`. A declared format with no year fails compile. Tests: [DeclaredDateRuleTests.cs](../src/RecDiffy.Tests/DeclaredDateRuleTests.cs), [DateParseClockTests.cs](../src/RecDiffy.Tests/DateParseClockTests.cs).
- **`symbol.map`** trims the value and looks it up in `map`. A value not in the map is kept as it is, unless `passthrough` is `false`, which makes it `UnknownSymbol`. A blank cell is null.
- **`identifier.map`** trims the value and stores it with `scheme` and `scope`. A blank cell is null.
- **`text.copy`** trims the value. A blank cell is null.
- **`text.regex`** reads the cell as invariant text and trims it. A blank cell is null. If `pattern` matches, every match is replaced with `replacement` (`$1` and `${name}` work), the result is trimmed, and `case` is applied; an empty result is null. If nothing matches, `passthrough` `true` keeps the trimmed text with `case` applied, and `false` makes the value null and raises `PatternNoMatch`. `to` must be a symbol or text field. The pattern is compiled once with .NET `NonBacktracking`, so matching is linear time. Lookarounds, backreferences and atomic groups are not supported. `replacement` may refer only to groups the pattern defines: `$2` with a one-group pattern, or `${id}` with no group named `id`, would otherwise be written as literal text into every value. `$$` is a literal dollar. An invalid or unsupported pattern, a reference to a missing group, a parameter given as a list or object, or a bad `ignoreCase`, `passthrough` or `case` value fails compile with `InvalidParameter`. Tests: [RegexTextRuleTests.cs](../src/RecDiffy.Tests/RegexTextRuleTests.cs), [RegexTextProfileTests.cs](../src/RecDiffy.Tests/RegexTextProfileTests.cs), [RegexTextGroupReferenceTests.cs](../src/RecDiffy.Tests/RegexTextGroupReferenceTests.cs).
- **`required.present`** raises `RequiredMissing` for each listed field that is null, which quarantines the row.

### Trading rules

`TradingRulePack.AddTo(registry)` adds these, and the two [attributions](#attributions). Compile a trading profile with `TradingRulePack.AddTo(RuleRegistry.CreateCore())`. Without the pack, each of these is `UnknownRule`.

| Rule | Phase | Required | Optional | Writes |
|---|---|---|---|---|
| `party.resolveLei` | `identify` | `from`, `to` | | `to`, an identifier in scheme `PARTY` |
| `party.resolveAlias` | `identify` | `from`, `to` | | `to`, an identifier in scheme `PARTY` |
| `side.resolve` | `derive` | `code`, `quantity` | `invertWhen`, `perspective` (default `Reporting_Perspective`), `asset` (default `AssetClass`) | `Side`, a symbol |
| `cash.toPerspective` | `derive` | `to`, `perspective`, `invertWhen` | | `to`, negated when the perspective is `invertWhen` |
| `quantity.absolute` | `derive` | `from`, `to` | | `to`, the absolute value rounded to its scale |
| `price.from32nds` | `parse` | `from`, `to` | | `to`, a decimal rounded to its scale |
| `price.dirtyToClean` | `derive` | `to` | | `to`, the clean price, rounded to its scale |
| `fees.inferFromNet` | `derive` | `to` | `cash` (`signed` or `unsigned`) | `to`, the fee, rounded to its scale |

- **`party.resolveLei`** looks the LEI up in `ReferenceDataSet.LeiToCode`. A blank value writes nothing. An LEI that is not in the reference data is `UnknownParty`. In version 1 it reads the field `from` first and the source column when the field holds nothing. In version 2 `from` is decided at compile, as for `quantity.absolute`: a column the side lists is read from the source and nothing else, and a name that is only a field is read as the field. A blank the source states writes nothing; an LEI that is not established (a field that holds nothing for any reason other than a blank the source states: a field no rule wrote on the row, an erased or unreadable one, one whose rule's `when` was unknown, or a column the row lacks) writes `to` as unknown, with the reason the input holds, and nothing is guessed. That reason does not make `to` open: see `party.resolveAlias`.
- **`party.resolveAlias`** looks the name up in `ReferenceDataSet.AliasToCode`, and writes only when `to` is still empty. A name that is not in the reference data is `UnknownParty`. It also reads `to`, so it can follow `party.resolveLei` on the same field as a fallback. Version 1 reads `from` as `party.resolveLei` does and fills any empty `to`. Version 2 reads `from` as `party.resolveLei` does, writes `to` as unknown when the name is not established, and fills a `to` only when it is open: the row holds no cell for `to`, or the cell is a blank the source states. A `to` that a rule wrote as unknown is not open, whatever reason it carries, `NeverWritten` included, and no alias fills it: an alias does not stand in for an LEI that could not be read, and a second alias does not fill what a first alias wrote as unknown.
- **`side.resolve`** reads the `code` column. `B`, `BOT` and `BUY` are `BUY`; `S`, `SLD` and `SELL` are `SELL`; `P`, `PAY`, `PAYFIXED` and `PAY_FIXED` are `PAY_FIXED`; `R`, `REC`, `RECEIVEFIXED` and `REC_FIXED` are `REC_FIXED`. With no code, the sign of `quantity` decides, and a `Swap` asset gives `PAY_FIXED` or `REC_FIXED`. `BUY` or `REC_FIXED` with a negative quantity is `SideSignConflict`. Anything else is `UndeterminedSide`. When the `perspective` equals `invertWhen`, the side is flipped. It reads the `asset` field, so declare that field and write it earlier. It always writes a field named `Side`, so declare that too. In version 1 each of `code`, `quantity` and `perspective` is the field first and the source cell when the field holds nothing, and a quantity that is blank or unreadable is the number an earlier rule wrote to the field of that name, else zero. In version 2 each is decided at compile: a column the side lists is read from the source and nothing else, so a blank cell is blank, an unreadable `quantity` is `DecimalParse` (or `FloatValue`), and the field of the same name never stands in for it; a name that is only a field is read as that field. A blank the source states is an answer: a blank code decides from the quantity, and a blank quantity is no quantity, so a row with neither is `UndeterminedSide`. An input that is not established is never read as an answer. When the side depends on it, `Side` is written as unknown: the code always, the quantity for `BUY`, `REC_FIXED` and for no code, the asset only when the sign of the quantity decides, and the perspective only when the call gives `invertWhen`. A field that holds nothing the source stated is unknown for the reason it holds nothing (`NeverWritten` for a field no rule wrote, `ConditionUnknown` for one whose rule's `when` was unknown, and so on), a column the row lacks with `ColumnAbsent`, and an unreadable quantity with `Unreadable`, beside its `DecimalParse` diagnostic. A blank `asset` class the source states is an answer, and it is not `Swap`: with no code, the sign of the quantity decides, and only a `Swap` gives `PAY_FIXED` or `REC_FIXED`.
- **`cash.toPerspective`** negates `to` when the `perspective` is `invertWhen`: a dealer-view row reports cash in the dealer's perspective, and this puts it in the internal view. Any other perspective, and an amount that is not a decimal, is left as read. In version 1 `perspective` is the field first and the source cell when the field holds nothing. In version 2 it is decided at compile: a column the side lists is read from the source and nothing else, and a name that is only a field is read as that field. A blank perspective is not `invertWhen`. A perspective that is not established writes `to` as unknown, so the compared amount is `Unresolved` and not left unnegated.
- **`quantity.absolute`** reads the number as `decimal.parse` does, in the side's culture. In version 1, when the cell is blank or unreadable and an earlier rule already wrote a decimal to `from`, it uses that. In version 2 `from` is decided at compile: a column the side lists is read from the source and nothing else, so a blank cell is blank and an unreadable one is `DecimalParse` (or `FloatValue`), and a field of the same name never stands in for it; a name that is only a field is read as the field an earlier rule wrote, and an empty field gives an empty field for the reason it is empty.
- **`price.from32nds`** reads `99-16` as 99 + 16/32. A trailing `+` adds 1/64. Anything else is `PriceParse`. In version 1 it reads the field `from` first and the source column when the field holds nothing. In version 2 it reads the column when the side lists it and otherwise the field, and never the other. The price is exact, so a field of scale 5 holds `99-01` (99.03125), and `99-01+` needs scale 6; at a smaller scale version 2 refuses the row with `DecimalBeyondScale`, and version 1 rounds.
- **`price.dirtyToClean`** writes the clean price into `to`, which holds the dirty price: dirty less accrued divided by quantity times 100. It reads the fields `Accrued` and `Quantity`. A price that holds nothing is left as it is, with the reason it holds nothing. An `Accrued` or a `Quantity` that holds nothing, for any reason, or a quantity of zero, is `PriceParse`: nothing stands in for the missing number, and the row is quarantined.
- **`fees.inferFromNet`** writes the fee a trade implies: for `BUY` and `PAY_FIXED`, net cash less principal less accrued; for `SELL` and `REC_FIXED`, principal plus accrued less net cash. It reads the fields `Side`, `AssetClass`, `Quantity`, `Price`, `Accrued` and `NetCash`. Principal is the quantity times the price, divided by 100 for a `Bond`; a `Swap`, a `Corporate` and any other asset class have none, and their fee is unknown. An accrued that is blank counts as zero on an `Equity` or a `Forward`; for any other asset class a blank accrued leaves the fee unknown. Version 1 reads every accrued that holds nothing as blank. Version 2 does not: only a blank the source states, and an accrued for which the row holds no cell (no rule wrote it on that row), count as zero. An accrued that a rule tried to write and could not establish (erased, unreadable, a column the row lacks, one whose rule's `when` was unknown, or one a rule wrote as unknown because its own input was never written) is not zero, and the fee is written as unknown for that reason, so a compared fee is `Unresolved`. A text cell in `Accrued` is unreadable. Any other input that holds nothing leaves the fee unknown, as it did.

For `ProfileBuilder`, the [TradingSideRules](../src/RecDiffy.RulePacks.Trading/TradingSideRules.cs) extensions add the same rules: `ResolveLei`, `ResolveAlias`, `ResolveSide`, `AbsoluteQuantity` and `From32nds`.

## Conditions

A condition is used by a rule's `when`, a field's `applicableWhen`, and a tolerance's `when`.

```json
{ "field": "AssetClass", "equals": "Bond" }
{ "field": "AssetClass", "notEquals": "Bond" }
{ "field": "AssetClass", "in": ["Bond", "Bill"] }
```

- **Give exactly one operand.** A condition with none is `MissingParameter`, and so is an empty `in` list. A condition with more than one is `MultipleOperands`, and the message names the clause: the matcher would read `equals` first, then `notEquals`, then `in`, and drop the rest with no sign.
- **`"equals": ""`** holds when the value is blank: null, an empty string, or whitespace only, from any source.
- **The value read** is the field's canonical value when a rule has written it: a decimal as invariant text, a date as `yyyy-MM-dd`, an identifier as its value. Otherwise it is the raw column, trimmed. A null cell reads as null.
- **A missing value** fails `equals` and `in`, and passes `notEquals`.
- **Comparison is ordinal.**
- **Format version 2 compares typed values.** An operand written without quotes is a number, and one written in quotes is text. `{ "field": "Quantity", "equals": 100 }` holds for a source value of `100`, `100.0` and `100.00`, on either side, because the field's value is compared as a number, not as its spelling. The subject decides which kind is allowed:
  - A Decimal field takes a number. `"equals": "100"` is `QuotedNumberOperand`: write `100`, not `"100"`. A number with more decimal places than the field's scale can never equal a value of the field, so it is `OperandBeyondScale`.
  - A Date field takes ISO text, `"2026-01-05"`, and is compared as a date. Anything else is `OperandNotDate`.
  - A Symbol, Identifier or Text field, or a source column, takes text, compared exactly (a column is trimmed first). A number there is `NumberOperandOnTextSubject`, so `bond` still does not equal `Bond`.
  - `""` names a blank for every subject, and every item of an `in` list follows these rules on its own.
  - A condition on a field whose value is empty is unknown, not false, and the engine does not fall back to a source column of the same name. A diff condition that is unknown leaves the entry Unresolved with the cause `ApplicabilityUnknown`. A name is a declared field when one is declared, and otherwise a listed source column.
  - A route's `equals` follows the same rule, so `route.byField` with `"equals": 100` routes a row holding `100.00`. A route names a declared field only: a route on a name that is only a source column is `UnknownField`, in version 2 as in version 1.
  - A number operand holds exactly or it is refused: a number the decimal type cannot hold exactly, such as one with too many digits or an exponent too small for it, is `OperandNotDecimal`. `100.250` and `1.0025e2` are accepted and are the operand `100.25`.
  - Format version 1 does not read a number operand. An unquoted operand in a condition makes the reader throw `InvalidOperationException`, and an unquoted route `equals` is reported as `WrongType` and left out, so the route is `MissingParameter`. Write the operand as text. This is how version 1 has always behaved, and it is not changed.
  - A number operand in a document of any other format version is refused with `NumberOperandNeedsVersion2`; a version 1 profile with a quoted operand compiles, hashes and runs as it always did. In the plan and the profile hash, `100` and `100.00` are one operand, and a number is distinct from text of the same digits.

## `consolidation`: lifecycles and packages

Consolidation runs on each side after normalization and before matching. Every field it names must be declared (`UnknownField`), and it reads canonical values, so a rule must write each of those fields.

### `lifecycle`

Collapses cancels and corrections into the row that survives.

| Key | Default | What it names |
|---|---|---|
| `action` | `EventAction` | The field holding the event's action. |
| `target` | `EventTarget` | The field holding the row key of the event it acts on. |
| `scope` | `Counterparty` | The field that groups row keys. A target is looked up in the same scope. |
| `corrTarget` | `CANC` | How a correction that names a cancel is read. With `CANC`, it replaces the row that cancel cancelled. `corrPointsAt` is an older name for the same key. `corrTarget` wins when both are present. |

- **`CANC`** cancels its target. **`CORR`** replaces its target. Any other non-blank action, such as `NEW`, is an ordinary event. A row with a blank action isn't an event and passes through, so no event can target it.
- **A chain** is a set of events linked by targets. It keeps exactly one survivor. The others are suppressed as `Superseded` or `CancelEvent`. If every event is cancelled, they are all `FullyCancelled`.
- **A chain that can't be resolved** is quarantined: `MissingLifecycleTarget`, `LifecycleCycle`, `LifecycleConflict` or `ChainMemberQuarantined`.

Tests: [LifecycleTests.cs](../src/RecDiffy.Tests/LifecycleTests.cs), [AdversarialLifecycleConflictTests.cs](../src/RecDiffy.Tests/AdversarialLifecycleConflictTests.cs).

### `packages`

Merges linked rows, such as the legs of a swap, into one item before matching. `packages` is a list, applied in order.

| Key | Default | What it does |
|---|---|---|
| `link` | `Parent_Link_ID` | The field whose value links the rows of one package. Rows with a blank link stay apart. |
| `role` | `Leg_Structure` | The field holding each row's role in the package. |
| `requiredRoles` | `[]` | Roles every package must have. A package missing one is quarantined with `IncompletePackage`. |
| `aggregate` | `{}` | How each field of the merged item is computed, keyed by field name. |

Aggregators:

| Aggregator | Result |
|---|---|
| `"Same"` | The legs' common value. Legs that disagree make the package `PackageInconsistent`. |
| `"Sum"` | The sum of the legs. The field must be `Decimal`. One unknown leg makes the total unknown. |
| `"FromRole(PAY)"` | The value of the leg with that role. No such leg is `IncompletePackage`. Several that disagree make it unknown, with `MembersDisagree`. |
| `"DifferenceByRole(PAY,REC)"` | The first role's value minus the second's. The field must be `Decimal` and both roles are required. Don't put a space after the comma: the role names aren't trimmed. |

- **A field with no aggregator** keeps its value when every leg agrees. Otherwise it is unknown, with `MembersDisagree` if the run uses the field.
- **Every role an aggregator names** must be in `requiredRoles` (`InvalidParameter`).
- **An unknown aggregator name** is `InvalidParameter` when the profile is parsed.

In code, use `PackageBuilder`. Tests: [PackageFieldRuleTests.cs](../src/RecDiffy.Tests/PackageFieldRuleTests.cs), [PackageRoleRowKeyTests.cs](../src/RecDiffy.Tests/PackageRoleRowKeyTests.cs), [PackageRawColumnRowKeyTests.cs](../src/RecDiffy.Tests/PackageRawColumnRowKeyTests.cs), [PackageLegCopyRowKeyTests.cs](../src/RecDiffy.Tests/PackageLegCopyRowKeyTests.cs), [AdversarialPackageNullTests.cs](../src/RecDiffy.Tests/AdversarialPackageNullTests.cs).

## `paths`: routes, passes and comparison

A path takes the rows its route accepts, matches them with its passes, and compares the matches with its `diff` settings.

```json
{ "id": "equities", "route": { "rule": "route.byField", "field": "AssetClass", "equals": "Equity" }, "passes": [], "diff": { "fields": {} } }
```

### `route`

| Rule | Takes |
|---|---|
| `route.all` | Every row. |
| `route.byField` | Rows whose `field` has the canonical value `equals`. Both keys are required. |

- **Each row goes to the first path that accepts it.**
- **Routes must not overlap** (`OverlappingRoute`). `route.all` overlaps every other route, so a profile with `route.all` has one path. Two `route.byField` routes overlap when they name the same field and value.
- **Routes on different fields compile.** A row both accept goes to the earlier path.
- **The value compared** is the field's value, so a decimal at scale 2 is `1.50`, not `1.5`.
- **`"equals": ""`** takes the rows whose `field` is blank, as a condition and a side-by-side filter read the same cell. Blank means null, an empty string, or whitespace only, from any source, so the route takes the blank rows of a CSV or Excel file too.
- **Version 2 takes only a blank the source states.** A field that no rule wrote, or that an unknown condition left empty, is unknown, not blank. A row whose route field is unknown is on no route, and shows as `LeftOnly` or `RightOnly`.
- **A route names a declared field.** A name that is only a source column is `UnknownField`, in both versions, and the read contract does not resolve it to a column.
- **A row no route accepts** gets its own `LeftOnly` or `RightOnly` entry, marked `Unrouted`.

### `passes`

| Key | Default | What it does |
|---|---|---|
| `id` | | The pass's name, reported as `CommittedBy`. |
| `pass` | | The pass rule. See the table below. |
| `key` | `[]` | Fields that must be equal for two rows to pair. |
| `block` | `[]` | Group passes: fields that must be equal for rows to be grouped. |
| `conserve` | `[]` | Group passes: decimal fields whose values must sum exactly. |
| `many` | | Group passes: the side with several rows, `left` or `right`. |
| `maxGroupSize` | `limits.maxGroupSize` | Group passes: the most rows in one group. Hard cap 16. |
| `conserveTolerance` | none | Format version 2, group passes: for each conserved field, the absolute distance a group's sum may be from the value on the one side. See [Format version 2](#format-version-2). Version 1 reports it as an unknown member and ignores it. |

| Pass | Matches | Needs |
|---|---|---|
| `match.sharedRef` | One row to one row, on a shared reference | `key`, or the defaults `Counterparty` and `TradeRef` |
| `match.naturalKey` | One row to one row | `key` |
| `match.reducedKey` | One row to one row. It works as `match.naturalKey` does; use it for a later pass with fewer key fields. | `key` |
| `match.groupSum` | Several rows on the `many` side to one row on the other | `block`, `conserve` and `many` |

- **Passes run in order of preference.** The earliest pass that has a match ready commits it first, and a committed row is gone for every other pass.
- **A pass needs a full key.** A row with a null key field isn't placed by that pass, and stays free for the others.
- **One row per side per key, or nothing.** A key with more than one row on a side is ambiguous. See [RESULTS.md](RESULTS.md#ambiguity).
- **The `TradeRef` veto.** When the profile declares a field named `TradeRef`, `match.naturalKey`, `match.reducedKey` and `match.groupSum` won't pair two rows whose `TradeRef` values differ. A missing value, or an identifier in the scheme `broker`, never vetoes. `match.sharedRef` doesn't apply the veto.
- **A group** has 2 to `maxGroupSize` rows. One row isn't a group. Every conserved field must sum exactly at its stored scale, and a row with a null conserved value isn't searched. Version 1 has no sum tolerance; version 2 may declare one with `conserveTolerance`.
- **A `key` on a group pass** is checked at compile but not used.
- **Every field a pass names** must be declared (`UnknownField`), not text (`TextKey`), and written by every side (`FieldNotProduced`).

Tests: [CascadeTests.cs](../src/RecDiffy.Tests/CascadeTests.cs), [VerificationTests.cs](../src/RecDiffy.Tests/VerificationTests.cs).

### `diff`

`diff.fields` sets how each compared field is judged. A compared field you don't list is compared exactly.

```json
"diff": {
  "fields": {
    "Price":      { "tolerance": { "relative": 0.0001 } },
    "Accrued":    { "tolerance": { "absolute": 0.01 }, "applicableWhen": { "field": "AssetClass", "equals": "Bond" } },
    "SettleDate": { "tolerance": { "days": 1 } },
    "NetCash":    { "tolerance": { "attributed": "trading.netCash" } }
  }
}
```

| Key | What it does |
|---|---|
| `tolerance` | How far the two values may differ. Without it, the field is compared exactly. |
| `tolerance.absolute` | The largest allowed difference. Inclusive. |
| `tolerance.relative` | The largest allowed difference as a fraction of the larger of the two absolute values. Inclusive. |
| `tolerance.days` | Date fields: the largest allowed gap in days. |
| `tolerance.attributed` | The name of an attribution formula. See [Attributions](#attributions). |
| `tolerance.when` | A condition that must hold on both sides for the tolerance to apply. |
| `attributed` | An attribution formula, set beside a numeric tolerance. It wins over `tolerance.attributed`. |
| `applicableWhen` | The field is compared only when this condition holds on at least one side. Otherwise it is `NotCompared`. |
| `combine` | Format version 2 only. How the field's value is obtained on an entry that combines several rows on a side: `"sum"`, `"same"` or `"none"` (leave the field out of combined entries). See [Format version 2](#format-version-2). Version 1 reports it as an unknown member and ignores it. |

The tolerance kind comes from the first match in this order:

1. `absolute` and `relative` together: `AbsoluteOrRelative`, which passes when either bound does.
2. `absolute`: `Absolute`.
3. `relative`: `Relative`.
4. `attributed`: `Attributed`.
5. `days`: `Days`.
6. None of these: `Exact`.

So `days` beside `absolute` is stored but doesn't set the kind.

- **Write `absolute` and `relative` as JSON numbers, or as invariant text** such as `"0.05"`. Text such as `"0,05"` is `InvalidParameter`. A bound of any other JSON type is treated as absent.
- **Write `days` as a JSON integer.** Text throws `InvalidOperationException`.
- **The kind must fit the field type** (`ToleranceMismatch`). `Decimal` takes `Exact`, `Absolute`, `Relative`, `AbsoluteOrRelative` and `Attributed`. `Date` takes `Exact` and `Days`. Every other type takes only `Exact`.
- **A diff field must be declared** (`UnknownField`) and written by every side (`FieldNotProduced`).

How the comparison works, rounding first and then the inclusive bound, is in [RESULTS.md](RESULTS.md#how-a-field-is-compared).

## Attributions

An attribution explains one field's difference by the differences in its root fields. Attributions are registered by name, as rules are. The trading pack registers two in `TradingRulePack.AddTo`: [AcceptedTermsNetCashAttribution.cs](../src/RecDiffy.RulePacks.Trading/AcceptedTermsNetCashAttribution.cs) and [ProRataToQuantityAttribution.cs](../src/RecDiffy.RulePacks.Trading/ProRataToQuantityAttribution.cs). `RuleRegistry.CreateCore()` registers none. Attributions moved out of the engine and behind these names in [#235](https://github.com/m-vaysman/recdiffy.net/issues/235).

Name an attribution in `tolerance.attributed`, or in `attributed` beside a numeric tolerance. Compile checks every name, in either place:

- **The name is registered** (`UnknownRule`). A trading attribution in a profile compiled without the trading pack fails this way.
- **Its required roots are declared fields** (`UnknownField`).

| Name | Required roots | Explains the difference when | Outcome when explained |
|---|---|---|---|
| `trading.proRataToQuantity` | `Quantity` | The right value equals the left value times the right `Quantity` over the left `Quantity`, at the field's scale. A left quantity of 0 never explains. | The outcome of `Quantity`. |
| `trading.netCash` | `Quantity`, `Price` | Every input is accepted (below), and the difference, at 2 decimal places, equals the change in principal plus the change in `Accrued` plus the change in `Fees`. Principal is `Quantity` times `Price`, divided by 100 when `AssetClass` is `Bond`, and by 1 for `Equity`, `Forward`, `Swap` and `Corporate`. The fee change is negated when `Side` is `SELL`, `REC_FIXED` or `REC`. | The worst outcome among the inputs that moved. If none moved, `Break`. |

- **An attribution beside a field that is not Decimal is refused (format version 2).** `attributed` beside a field declared Symbol, Identifier, Text or Date fails with `AttributedOnNonDecimalField`, because a cell that is not a Decimal reads as 0 and a formula over 0 would accept any difference. The same is refused for `tolerance.attributed` as `ToleranceMismatch`, in both versions. A term of the attribution (the numeric fields it adds up: `Quantity` for pro rata; `Quantity`, `Price`, `Accrued` and `Fees` for net cash) declared as anything but Decimal fails with `AttributionTermNotDecimal`. A selector (`AssetClass` and `Side` for net cash) declared Decimal or Date fails with `TextArgumentOnTypedField`, as a rule argument does. Version 1 compiles all of these and reads them as it always did.
- **When the formula doesn't explain the difference,** the field keeps its own outcome. A numeric tolerance beside `attributed` still applies.
- **`FieldDiff.AttributedTo`** lists the roots: `Quantity` for pro rata, and the roots that moved, in the order above, for net cash.
- **An explanation is accepted only when every term of its arithmetic was accepted by the profile.** The engine decides this once, for every attribution that declares its inputs (`AttributionInputs`, in the compiled plan), and no attribution repeats it. The terms are the numeric fields the formula adds up. The selectors are the fields that choose the formula, such as `AssetClass` and `Side`. Net cash declares `Quantity`, `Price`, `Accrued` and `Fees` as terms, and `AssetClass` and `Side` as selectors. Pro rata declares `Quantity`. For each input, in this order:
  - **An input that is a `Break` keeps the `Break`.** The field keeps its measured outcome, and a root break is never explained away.
  - **An input that differs and that the profile did not accept ends the explanation.** That covers a field left out of the comparison (for example by `applicableWhen`) whose two values differ, and a selector that differs between the sides. An input the profile accepted (`Exact`, or `WithinTolerance` by its own tolerance) does not.
  - **An unknown input leaves the explanation unavailable.** A value that no rule wrote, that could not be read, or that a rule erased is unknown, and an unknown is never read as 0 and never taken from one side alone. In format version 2 the field is `Unresolved` with the cause `AttributionInputUnknown`, and `Delta` still holds the measured difference. Version 1 has no `Unresolved` outcome, so the field keeps its measured outcome.
  - **A blank that the source states is a value of nothing.** A term blank on both sides, or blank on one side and `0` on the other when the profile did not compare it, adds nothing. A compared term that is blank on one side and `0` on the other is a `Break` of its own.
  - **A selector is compared as text, on both sides.** An empty `AssetClass`, or one the formula does not price (anything but `Bond`, `Equity`, `Forward`, `Swap` or `Corporate`), leaves net cash unexplained: no asset class is priced per unit by default.
  - **An input the profile does not declare** is not part of the reconciliation, so both sides read as a blank in it. A profile that declares no `Fees` explains net cash only when the declared terms close the arithmetic by themselves. This is format version 2 only: see the next point.
  - **Format version 1 only ever gets stricter than the release before the read contract.** A term that is not a compared field of the entry (declared with a role other than `Key` or `Economic`, or not declared) and is the same on both sides contributes nothing in format version 2 and nowhere else. In format version 1 such a term leaves net cash a `Break`, as it always did, and `FieldDiff.AttributedTo` still names the roots that moved. A format version 1 result is never more favourable than that release gave, and where its outcome is the same, every other part of the result is the same too. The results that became less favourable are listed in [RESULTS.md](RESULTS.md#format-version-1-results-that-changed). Whether the uncompared-term rule should also reach a term the profile does not declare is an open question for the owner. In format version 1 an explanation is unavailable when an input is not established on the row (no rule wrote it, its rule left it empty, it is read from a column the source lacks, or it is declared with a type other than `Decimal` and holds a value; `AssetClass` and `Side` also when the profile does not declare them), when a term the entry does not compare differs between the sides, or `AssetClass` or `Side` differs, or when `Side` is blank on both rows and the fee moves. The row is the row the entry compares, as the result reports it: for an entry that combines several rows on a side it is the combined row, where a field the members disagree on and a sum with an empty member after a valued one are not established, and a sum whose first member is blank still reads as a blank the source states. Net cash is then a `Break` with no attribution unless the field's own tolerance accepts the difference. The field's own tolerance does not accept the difference when net cash would be a `Break` if it had no `attributed`: with no tolerance beside `attributed`, or when that tolerance's own `when` does not hold on the entry, no difference is accepted. When the tolerance accepts it, net cash keeps the outcome the release gave, which can itself be a `Break` when a root breaks. [RESULTS.md](RESULTS.md#format-version-1-results-that-changed) states the rule and gives examples.
  - **An attribution that declares no inputs** is held to its required roots, as before: each must be a compared field.
- **Order doesn't matter.** Every field is measured first. Pro rata is settled from those measurements, and net cash last, so a root with its own attribution counts with the outcome that attribution gives it.

Tests: [Issue73AttributionContractTests.cs](../src/RecDiffy.Tests/Issue73AttributionContractTests.cs), [Issue73AttributionTermsTests.cs](../src/RecDiffy.Tests/Issue73AttributionTermsTests.cs), [AttributedDiffTests.cs](../src/RecDiffy.Tests/AttributedDiffTests.cs), [AttributionCompileTests.cs](../src/RecDiffy.Tests/AttributionCompileTests.cs), [TradingAttributionTests.cs](../src/RecDiffy.Tests/TradingAttributionTests.cs), and `Attributes_a_partial_fill_to_quantity` in [DiffTests.cs](../src/RecDiffy.Tests/DiffTests.cs).

## `limits`: search limits

The limits bound the group search in `match.groupSum`. They don't affect pair passes.

| Key | Default | What it bounds |
|---|---|---|
| `maxGroupSize` | 8 | The most rows in one group, unless a pass sets its own. Hard cap 16 (`LimitExceeded`). |
| `maxBlockItems` | 24 | The most rows on the many side in one connected component of a block. A larger one isn't searched: `SearchIncomplete` with `BlockTooLarge`. |
| `maxTargetsPerComponent` | 8 | The most target rows in one component. A larger one isn't searched: `BlockTooLarge`. |
| `maxNodesPerTarget` | 250000 | The search budget for one target. When it runs out: `SearchIncomplete` with `BudgetExhausted`. |

- **Write each limit as a JSON integer.** A number that isn't an integer falls back to the default. A string throws `InvalidOperationException`.
- **Only `maxGroupSize` has a hard cap.** The others are yours to set, but the search cost grows quickly with block size. The measured cost of raising them is in [CAPACITY.md](CAPACITY.md#the-largest-reconciliation).

Tests: [AdversarialSearchLimitTests.cs](../src/RecDiffy.Tests/AdversarialSearchLimitTests.cs), and `Commits_blocks_under_the_limit_and_leaves_an_oversize_block_unresolved` in [VerificationTests.cs](../src/RecDiffy.Tests/VerificationTests.cs).

## Format version 2

Set `"formatVersion": 2` for a strict profile. Version 1 compiles and hashes exactly as before. Version 2 refuses what it cannot run as written, with a named error and the path in the message.

- **Unknown and unused content is refused.** Every reader diagnostic is a compile error: `UnknownMember`, `UnknownPhase`, `UnknownSide`, `RepeatedMember`, `WrongType`, `NullValue`, `LenientEnum`, `ShadowedMember`. Two more are new, and are reported to version 1 as diagnostics only: `UnusedMember` (`maxGroupSize` on a `match.sharedRef` pass) and `UncomparedField` (a `diff.fields` entry for a field whose role is not Key or Economic).
- **Raw reader exceptions become profile errors:** `WrongType`, `MissingParameter` and `RepeatedMember`, with the path where the reader stopped. Version 1 still throws the raw exception.
- **Rule arguments are checked** for a rule that declares them (every core and trading rule): `UnknownArgument` for a name the rule does not read, and `InvalidParameter` for a value of the wrong kind (text, list or object). A rule that declares nothing is not checked.
- **`MissingScale`:** a Decimal that is compared (Key or Economic) or conserved by a group pass must write `scale`. Version 1 reads a missing scale as 0.
- **`MissingColumns`:** each side must list `sources.<side>.columns`. `UnknownColumn` also applies when a diff condition names a column that only one side lists.
- **What each name reads is decided at compile and listed in the plan.** A rule `when` and a diff condition name the declared field when there is one, and otherwise the listed column. A route names a declared field only. A rule argument names what its rule declares:
  - A source column: `from` of every core rule. A declared field of that name is not enough, so a `from` the side does not list is `UnknownColumn`.
  - A declared field: `formatBy` of `date.parse`, `fields` of `required.present`, `asset` of `side.resolve`.
  - The column when the side lists it, and otherwise the declared field: `from` of `quantity.absolute`, `price.from32nds`, `party.resolveLei` and `party.resolveAlias`; `code`, `quantity` and `perspective` of `side.resolve`; `perspective` of `cash.toPerspective`. When it is the field, an earlier rule of the side must write it, or compile fails with `FieldReadBeforeWrite`. The rule reads what the plan says and never the other: a column is read from the source, and a blank or unreadable cell is not replaced by the field of the same name or by an earlier value; a field is read as its value and its state, and one that holds nothing the source stated is not an answer.
  - A name the rule reads by default, such as `Reporting_Perspective` for `side.resolve` with `invertWhen`, is checked like a written one.
  - An argument that a rule reads as text may not name a field of type Decimal or Date: compile fails with `TextArgumentOnTypedField`, which names the rule, the argument, the field and its type. The text of a Decimal keeps its scale (`1` and `1.00` are different text) and the text of a Date is its format, so equal values would read as different text. The arguments are `formatBy` of `date.parse`; `from` of `price.from32nds`, `party.resolveLei` and `party.resolveAlias`; `code`, `perspective` and `asset` of `side.resolve`; `perspective` of `cash.toPerspective`. Name the source column that holds the text, or a Text, Symbol or Identifier field. A listed column is raw text and stays allowed. The same refusal applies to a field a rule reads as text by a name fixed in the rule: `Side` and `AssetClass` for `fees.inferFromNet`. Version 1 compiles the same profile and reads the field's display text as it always did.
  - `CompiledProfile.Plan` lists every read: `ConditionRead`, `Reads`, `WritesType` and `WritesNumber` of a rule, `RouteRead` of a path, and `ApplicableWhenRead`, `ToleranceWhenRead` and `AttributionInputs` of a compared field. They are null in version 1, whose plan and hash are unchanged. The version 2 hash covers them. In version 2 `ReadsColumns` lists the reads whose source is a column, and a condition's column, so a name that is only a field is never listed as a column, and `ReadsFields` lists the fields the rule reads whatever its arguments say together with the fields its arguments resolve to. Version 1 lists what it always did.
- **Rules state what they write:**
  - `FieldNotProduced` for any Key or Economic field that a side does not write.
  - `WritesOwnInput` when a rule that does not rewrite its input writes the field it reads.
  - `RuleWritesWrongType` when a rule that declares the type it writes (`decimal.parse` writes a Decimal, `date.parse` a Date, `symbol.map` a Symbol, `text.copy` a Text, `identifier.map` an Identifier) is pointed at a field of another type. Version 1 compiles it and the rule breaks row by row.
  - `AmbiguousWrite` for any two writers of one field on one side whose `when` clauses are not provably exclusive, not only adjacent writers. Exclusive means the same field, with `equals` against a different `equals`, or `equals` against a `notEquals` of the same text, and no rule between the two writes that field. An `in` list is never proven exclusive.
- **A combined entry compares only what the profile says how to obtain, and a profile that does not say is refused.** Only a `match.groupSum` pass commits an entry that holds more than one row on a side; the other passes match one row against one row. Version 1 sums every compared number the pass did not match on. Version 2 does not guess. For each path with a `match.groupSum` pass and each field it compares, every such pass must cover the field, or the field must declare `combine`; otherwise `MissingCombine` names the path, the field and the passes that do not cover it. A pass covers a field by conserving it (a sum) or by matching on it (its block). Write `"combine": "sum"`, `"same"` or `"none"`:
  - A field the pass `conserve`s is summed.
  - A field with `"combine": "sum"` under `diff.fields` is summed. It must be a Decimal (`CombineSumNeedsDecimal`). A blank member makes the sum unknown (`IncompleteSum`), and a sum past the decimal range is unknown (`Overflow`).
  - A field with `"combine": "same"` takes the one value every member holds. If the members differ it is unknown (`MembersDisagree`); a text the members disagree on is still read as any one of its members. If every member is blank in the source it is a blank.
  - A field with `"combine": "none"` is left out of combined entries (and still compared on a pair of single rows). It is not a difference and not unknown: the entry lists it as `NotCombined` evidence, and the field coverage counts it apart. An entry that is left with nothing it compared is `NothingCompared`.
  - Keys and block fields the pass matched on are equal by construction and are not compared.
  - Errors: `MissingCombine`, `UnknownCombine` (a value other than `sum`, `same` or `none`) and `CombineContradictsConserve` (`same` or `none` on a field a pass of the path conserves).
- **A conserved sum may declare a tolerance.** Three rows of 33.33 at scale 2 sum to 99.99, so a group does not conserve against 100.00. A `match.groupSum` pass may write `"conserveTolerance": { "Quantity": "0.01" }`: a number, or text such as `"0.01"`, read with the invariant culture. A subset of 2 to `maxGroupSize` rows is then a group when, for every conserved field, the distance between the sum of its rows and the value on the one side is at most that field's tolerance. Both are worked out with `CheckedDecimal`, and a sum or distance past the decimal range is not a group.
  - **Absent or 0 is exact.** A field with no entry, or an entry of 0, and a pass that declares nothing a distance past 0, run the exact search and hash as they did. Only a pass with a tolerance past 0 runs the tolerant search. Version 1 never does: it reports `conserveTolerance` as an unknown member and ignores it, and a document built in code that carries it under version 1 is refused (`ConserveToleranceNeedsVersion2`).
  - **The search is complete within its limits.** It walks the same rows, in the same order, under the same `maxGroupSize` and `maxNodesPerTarget`, as the exact search, and cuts a branch only when no completion could land within the first field's tolerance. A budget that runs out is `SearchIncomplete`, never a silent miss. A tolerance cuts less, so it can take more nodes than the exact search of the same rows.
  - **Ambiguity is reported as it is for exact sums.** A second group makes the target `Ambiguous`, and so does a group that takes part of a class of equal rows, or two targets that draw the same rows. An exact group does not outrank one within the tolerance: rows 60.00, 40.00 and 40.01 against 100.00 with a tolerance of 0.01 are two groups, so `Ambiguous`. With no tolerance the same rows are one exact group.
  - **A group committed within a tolerance says so.** The conserved field is not equal by construction on that entry. Its diff is `WithinTolerance`, with the measured distance as the delta (the right sum less the left sum) and the tolerance `ConserveAbsolute`, and the entry's outcome is `WithinTolerance`. A group whose sum is exact is `Exact`, as before. The field may not also declare `tolerance` under `diff.fields` (`ConserveToleranceWithFieldTolerance`): a conserved sum declares its tolerance once.
  - **Errors:** `ConserveToleranceUnknownField` (a field the pass does not conserve), `ConserveToleranceNegative`, `ConserveToleranceNotNumber` (not a number, or text such as `"0.01"`), `ConserveToleranceBeyondScale` (finer than the field's scale: a tolerance of 0.005 at scale 2 would read as 0, so write what you mean), `ConserveToleranceWithFieldTolerance` and `ConserveToleranceNeedsVersion2`.
  - **It is in the plan and the hash.** `PassPlan.ConserveTolerance` lists each field with a tolerance past 0, and the hash covers it. A tolerance of 0 and none hash alike. `ProfileWriter` writes the member back.
- **A source decimal finer than its field's scale is refused, not rounded.** When `decimal.parse` reads a number from the source into a Decimal field and the number has a non-zero digit beyond the field's scale, the row is quarantined with `DecimalBeyondScale` (Invalid), the cell is empty (reason `Unreadable`), and nothing is rounded and kept. 33.333 at scale 2 is refused; 33.330 loses nothing and is 33.33; at scale 0, `5.0` is accepted and `5.1` is refused. Version 1 rounds silently as it always did. The same step serves every rule that reads a number from the source: `decimal.parse`, `decimal.scale`, `quantity.absolute` and `price.from32nds`. It is applied to the exact result of the conversion the rule declares, not to the source text: after the factor of `decimal.scale`, after the absolute value, after the 32nds arithmetic. So `0.1` with factor `1000` at scale 0 is `100` and is accepted, and `12345` with factor `0.001` at scale 2 is `12.345` and is refused. A rule that computes a number from fields the row already holds (`price.dirtyToClean`, `fees.inferFromNet`) rounds by definition, and so does a sum; the plan says which is which in `WritesNumber` (`Source` or `Derived`). There is no member to turn it off: a field that is to hold a rounded value must be given a scale the source fits. The check needs the field's scale, which version 2 already requires (`MissingScale`). Tests: [SemanticsGroupC7bTests](../src/RecDiffy.Tests/SemanticsGroupC7bTests.cs).
- **The hash is the hash of the plan.** It covers the format version, the fields, each side's resolved reading, columns, rules, lifecycle and packages, and each path's passes and compared fields (`CompiledProfile.Plan`). It leaves out `profileId`, `version`, member order, white space, and defaults written out. A culture nobody declares is the server's, which no hash can hold, so declare one. How a number is written (`0.1` and `0.10`) still changes it.

Tests: `SemanticsGroupC1Tests.cs`, `SemanticsGroupC2Tests.cs`, `SemanticsGroupA8bTests.cs`, `SemanticsGroupC8Tests.cs`, `SemanticsGroupC9Tests.cs`, `SemanticsGroupC7Tests.cs`, `SemanticsGroupC7OracleTests.cs`.

## The profile hash

`CompiledProfile.Hash` is a SHA-256 of the profile's content, and each result records it as `result.Run.ProfileHash`.

- **Field order doesn't change it.** Fields are sorted by name first.
- **Rule order and path order do.** They change what a run does.
- **Whitespace, and the order of keys inside an object, don't.** The hash is built from the parsed document.
- **How a number is written does.** `0.1` and `0.10` hash differently, in a tolerance bound or a rule parameter.
- **Declaring a culture does,** even when it equals the server's. A profile that declares none keeps the hash it had before culture settings existed.

Tests: [ProfileReloadHashTests.cs](../src/RecDiffy.Tests/ProfileReloadHashTests.cs), [ConditionOperandHashTests.cs](../src/RecDiffy.Tests/ConditionOperandHashTests.cs).

## Compile errors

Each error is a `ProfileError` with a `Code` and a `Message`. The message names the field, rule, pass or path.

**Raised by `ProfileDocument.Parse`.** It stops at the first problem, except that missing required keys are reported together.

| Code | Cause | What to do |
|---|---|---|
| `InvalidJson` | The text isn't JSON, or its root isn't an object. | Fix the JSON. The message gives the position. |
| `MissingParameter` | `formatVersion`, `profileId`, `version`, `fields` or `paths` is missing. | Add the key. |
| `InvalidParameter` | An unknown `type`, `role` or `midpoint` name; a `culture` that isn't a string; a `strictDateFormats` that isn't `true` or `false`; a `columns` that isn't a list of strings; a bound written as text that isn't an invariant number; an unknown aggregator. | Use the exact names and formats in this reference. Names are case-sensitive. |

**Raised by `Reconciler.Compile`, all together** (except as noted under the table):

| Code | Cause | What to do |
|---|---|---|
| `UnsupportedFormat` | `formatVersion` isn't 1. | Set it to 1. |
| `DuplicateField` | Two fields share a name. | Rename or remove one. |
| `InvalidParameter` | A `scale` outside 0 to 28; `Sum` or `DifferenceByRole` on a field that isn't `Decimal`; an aggregator role missing from `requiredRoles`; a blank or repeated entry in a side's `columns`; a `date.parse` format with no year. | Fix the value. Add a year to the format, such as `dd/MM/yyyy`. |
| `UnknownCulture` | A `culture` this host doesn't know. A host in invariant-globalization mode, such as the AOT host, knows only `""`. | Use a culture name the host has, or `""`. |
| `UnknownRule` | A rule, route, pass or attribution name isn't registered. | Check the spelling. For trading rules and attributions, compile with `TradingRulePack.AddTo(RuleRegistry.CreateCore())`. |
| `WrongPhase` | A rule is listed under a phase it doesn't belong to. | Move it. The phase of each rule is in the tables above. |
| `MissingParameter` | A rule's required parameter; `route.byField` without `field` or `equals`; a group pass without `block`, `conserve` or `many`; `match.naturalKey` or `match.reducedKey` without `key`; an empty `paths` list; `DifferenceByRole` with one role; a condition with no operand, or an empty `in` list. | Add what the message names. |
| `UnknownField` | A rule, route, pass, diff entry, lifecycle setting, package setting or aggregator names a field that isn't declared, or an attribution's required root isn't declared. | Declare the field, or fix the name. |
| `FieldReadBeforeWrite` | A rule reads a field before any rule writes it. | Move the writing rule earlier, or into an earlier phase. |
| `TextArgumentOnTypedField` | Format version 2: a rule argument that the rule reads as text names a Decimal or a Date field. The same code is raised for a field a rule reads as text by a name fixed in the rule (`Side` and `AssetClass` for `fees.inferFromNet`), and for an attribution selector (`Side` and `AssetClass` for `trading.netCash`) declared Decimal or Date. | Name the source column that holds the text, or a Text, Symbol or Identifier field. For a fixed name or a selector, declare the field Text, Symbol or Identifier. |
| `AttributedOnNonDecimalField` | Format version 2: `attributed` is set beside a field that is not Decimal. | Declare the field Decimal, or leave the attribution out. |
| `AttributionTermNotDecimal` | Format version 2: a field that an attribution adds up is not declared Decimal. | Declare the field Decimal. |
| `RuleWritesWrongType` | Format version 2: a rule writes a type that its target field does not have, such as text into a Decimal field. | Declare the field with the type the rule writes, or write a different field. |
| `AmbiguousWrite` | Two rules write one field, and their `when` clauses don't exclude each other. | Remove one, or give them exclusive `when` clauses. |
| `TextKey` | A pass uses a `Text` field, or a field with the role `Text`, in its key, block or conserve list. | Use a `Symbol` or `Identifier` field. |
| `FieldNotProduced` | A pass or diff names a field that a side's rules never write. | Add a rule on that side that writes it. |
| `ToleranceMismatch` | The tolerance kind doesn't fit the field type. | See the fit rules under [`diff`](#diff). |
| `UnknownColumn` | A side that declares `sources.<side>.columns` names a source column that is neither a declared field nor listed. | Fix the spelling, or add the column to the side's `columns`. |
| `OverlappingRoute` | Two paths' routes overlap. | Give each path a distinct route. |
| `MultipleOperands` | A condition's `when` or `applicableWhen` declares two or more of `equals`, `notEquals` and `in`. | Give exactly one operand. |
| `QuotedNumberOperand` | Format version 2: a condition or route operand on a Decimal field is written as text. | Write the number without quotes: `0`, not `"0"`. |
| `NumberOperandOnTextSubject` | Format version 2: a number operand on a Symbol, Identifier or Text field, or a source column. | Write the operand as text in quotes. |
| `OperandBeyondScale` | Format version 2: a number operand has more decimal places than its Decimal field's scale. | Use at most the field's scale of decimal places. |
| `OperandNotDate` | Format version 2: an operand on a Date field is not ISO `yyyy-MM-dd` text. | Write the date as `"2026-01-05"`. |
| `NumberOperandNeedsVersion2` | A document that is not format version 2 carries a number operand. | Write the operand as text, or set `"formatVersion": 2`. |
| `LimitExceeded` | `maxGroupSize` is over 16, in `limits` or on a pass. | Use 16 or less. |

When `date.parse` has a format with no year, compile stops at that error and reports nothing else. When two fields share a name, compile stops after the `DuplicateField` check and reports only `DuplicateField`, `UnsupportedFormat` and scale errors.

**Raised by `ProfileBuilder.Build()`:** these structural codes are in `ProfileProblemCodes`. `Build(registry)` then adds the compile errors above, each with the location `compile`.

| Code | Cause |
|---|---|
| `DuplicateField` | A field is declared more than once. |
| `UndeclaredField` | A route, `required.present`, `formatBy`, lifecycle or package setting names an undeclared field. |
| `UndeclaredRuleTarget` | A rule's `to` isn't a declared field. |
| `UndeclaredPassField` | A pass's key, block or conserve list names an undeclared field. |
| `UndeclaredDiffField` | A diff entry names an undeclared field. |
| `ToleranceMismatch` | The tolerance kind doesn't fit the field type. |
| `DuplicatePath` | Two paths share an id. |
| `DuplicatePass` | Two passes in one path share an id. |
| `MissingPath` | The profile has no path. |

`Reconciler.Compile` doesn't check for duplicate path or pass ids. Only the builder does.

Tests: [ProfileCompileCheckTests.cs](../src/RecDiffy.Tests/ProfileCompileCheckTests.cs), [ProfileCompileGapTests.cs](../src/RecDiffy.Tests/ProfileCompileGapTests.cs), [ConditionOperandCompileTests.cs](../src/RecDiffy.Tests/ConditionOperandCompileTests.cs), [ProfileBuilderTests.cs](../src/RecDiffy.Tests/ProfileBuilderTests.cs), [ProfileCompileTests.cs](../src/RecDiffy.Tests/ProfileCompileTests.cs).

## Run diagnostics

A run reports problems with input rows as diagnostics on `RowResult.Diagnostics`. An `Invalid` diagnostic quarantines the row. A `Warning` doesn't.

| Code | Severity | Raised by | Cause | What to do |
|---|---|---|---|---|
| `DecimalParse` | Invalid | `decimal.parse`, `decimal.scale`, `quantity.absolute` | The text isn't a number in the side's culture. | Check the side's culture in `result.Run.Reading`. `1.5` on a de-DE side isn't a number. |
| `FloatValue` | Invalid | `decimal.parse`, `decimal.scale`, `quantity.absolute` | The source gave a `float` or `double`. | Supply a `decimal` or text. |
| `DecimalBeyondScale` | Invalid | `decimal.parse`, `decimal.scale`, `quantity.absolute`, `price.from32nds`, format version 2 only | The number the source states, after the rule's exact conversion, has a non-zero digit beyond the field's scale, so rounding it would keep a value the source never gave. `Field` is the field and `RawText` the source text. | Give the field a scale the source fits, or correct the source. |
| `DateParse` | Invalid | `date.parse` | The text matches no declared format, or no format is declared. With `formatBy`, the row's party is missing or has no format with a year; then even a blank or a typed date is `DateParse`. | Add the format, or the party's format to the reference data. |
| `UnknownSymbol` | Invalid | `symbol.map` | The value isn't in `map`, and `passthrough` is `false`. | Add it to the map. |
| `PatternNoMatch` | Invalid | `text.regex` | The `pattern` matches nothing in the value, and `passthrough` is `false`. | Fix the pattern, or set `passthrough` to `true`. |
| `RequiredMissing` | Invalid | `required.present` | A required field is null. | Fix the source, or drop the field from the list. |
| `UnknownParty` | Invalid | `party.resolveLei`, `party.resolveAlias` | The LEI or name isn't in the reference data. | Add it to `ReferenceDataSet`. |
| `UndeterminedSide` | Invalid | `side.resolve` | The side code isn't one the rule knows, or there is no code and no nonzero quantity to decide from. | Use a known code, or supply the quantity. |
| `SideSignConflict` | Invalid | `side.resolve` | `BUY` or `REC_FIXED` with a negative quantity. | Check the source. |
| `PriceParse` | Invalid | `price.from32nds` | The text isn't a 32nds price such as `99-16` or `99-16+`. | Fix the source, or use `decimal.parse`. |
| `MissingKey` | Invalid | `intake` | The row-key column is blank. | Fill the key, or drop `rowKey` to key by position. |
| `DuplicateConflict` | Invalid | `duplicates` | Two rows on one side share a row key but differ. | Fix the source, or choose a key that is unique. |
| `DuplicateRowCollapsed` | Warning | `duplicates` | Identical rows with one key were collapsed into one. | Nothing, unless the copies are unexpected. |
| `MissingLifecycleTarget` | Invalid | `consolidation` | A `CANC` or `CORR` has no target, or any event names a target that isn't an event in the same scope. | Fix the target or the scope. |
| `LifecycleCycle` | Invalid | `consolidation` | A chain's targets form a loop. | Fix the targets. |
| `LifecycleConflict` | Invalid | `consolidation` | A chain leaves more than one survivor. | Fix the chain so one event survives. |
| `ChainMemberQuarantined` | Invalid | `consolidation` | Another row in the chain is quarantined, or one of its keys has several copies. | Fix that row. Its own diagnostic names the cause. |
| `IncompletePackage` | Invalid | `package` | A required role, or a role an aggregator needs, is missing. | Supply the leg, or change `requiredRoles`. |
| `PackageInconsistent` | Invalid | `package` | Legs disagree on a `Same` field. | Fix the legs, or use another aggregator. |
| `MembersDisagree` | Warning | `aggregate`, `package` | The rows of a group or package hold different values for a field the run uses. The field is unknown on the combined item. | Check whether the field should be a block field or have an aggregator. |
| `AggregateOverflow` | Warning | `aggregate`, `package` | A sum or difference is past the decimal range. The value is unknown. | Check the source amounts. |

`SearchIncomplete` with `BlockTooLarge` or `BudgetExhausted` isn't a diagnostic. It is the detail on an entry's trail. See [RESULTS.md](RESULTS.md#incomplete-search).

## Troubleshooting

| Symptom | First thing to check |
|---|---|
| `ProfileCompileException` | Its `Errors` list. Each message names what to fix. |
| `InvalidOperationException` from `ProfileDocument.Parse` | A value has the wrong JSON type, such as `"scale": "2"` or a limit written as text. |
| A setting seems to have no effect | The key's spelling and case. Unknown keys are ignored. |
| A tolerance has no effect | The field's role. Only `Key` and `Economic` fields are compared. |
| Every row on one side is unmatched | That side's `normalization` block. A side with no rules writes no fields. |
| A row is quarantined | Its diagnostics. See [Run diagnostics](#run-diagnostics). |
| Rows remain unmatched | Their key values in `result.Canonical(row)`, the route, and the pass order. |
| Many rows are `Ambiguous` | Whether the key tells the rows apart. Add a field, or an earlier pass with a stricter key. |
| Many rows are `SearchIncomplete` | The pass's `block`. Narrow it before raising `limits`. |
| Records match but show `Break` | `Diffs`, the tolerances, and whether one side is null. |
| A number that looks right is `DecimalParse` | The side's culture in `result.Run.Reading`. |
| Columns are missing | `ProfileCheck.AgainstHeaders`, before you read the files. |

## Known gaps

None is listed now. The six defects this section used to list (#254, #287, #288, #289, #290 and #291) are fixed on `dev`.
