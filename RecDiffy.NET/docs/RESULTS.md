# Reading a reconciliation result

`Reconciler.Run` and `Reconciler.RunAsync` return an `IReconciliationResult`. This guide explains what each part of it means, and how to report it without overstating what was found.

`Entries` and `Rows` are `ImmutableArray` values. Enumerate them as before, and use `Length` for the count. `BuildSideBySide` returns an `ISideBySideView`, whose `Lines` are an `ImmutableArray` and whose cells are an ordinal `ImmutableDictionary`. The concrete result types are internal, so a host cannot cast the result to a list or a dictionary and change it. `Trace` stays an `IReadOnlyList<TraceStep>`.

The engine owns `IReconciliationResult` and `ISideBySideView`. A host reads them, and may implement them as a fake in a test. A later release may add members to either interface, so a host's own implementation may need the new members before it compiles against that release. Members are not removed or changed without a breaking-change note.

The types are in [IReconciliationResult.cs](../src/RecDiffy/Results/IReconciliationResult.cs), [ResultEntry.cs](../src/RecDiffy/Results/ResultEntry.cs), [RowResult.cs](../src/RecDiffy/Results/RowResult.cs), [RunSummary.cs](../src/RecDiffy/Results/RunSummary.cs) and [Alignment.cs](../src/RecDiffy/Results/Alignment.cs). The result is assembled in [ResultBuilder.cs](../src/RecDiffy/Results/ResultBuilder.cs). For the profile settings that shape a result, see [PROFILES.md](PROFILES.md).

Two rules to keep in mind:

- **Matched doesn't mean balanced.** Matching decides which records belong together. Comparison then decides whether their values agree. A matched entry can hold a break.
- **Missing isn't zero.** A blank or unreadable value is unknown. RecDiffy never reads it as 0.

## What the result holds

| Member | What it is |
|---|---|
| `Entries` | One `ResultEntry` per group of rows: a match, an ambiguous cluster, an incomplete search, or one unmatched row. |
| `Rows` | One `RowResult` per input row, so every input row appears exactly once. |
| `Summary` | A `RunSummary` of counts. Some count entries and some count rows. See [Counting](#counting). |
| `Run` | A `RunInfo`: the profile hash, the reference data id and hash, the engine version, and how each side's text was read. |

An entry can hold many rows. A row belongs to at most one entry, and `RowResult.EntryId` names it.

## When there is no result

Two failures throw an exception. Neither returns a partial result.

- **The profile doesn't compile.** `Reconciler.Compile` throws `ProfileCompileException`. Its `Errors` property lists the problems, each a `ProfileError` with a `Code` and a `Message`. No compiled profile is returned, so there is nothing to run.
- **The run is cancelled.** `Reconciler.Run` and `Reconciler.RunAsync` throw `OperationCanceledException` when their `CancellationToken` is cancelled. The token is checked while the sources are read, between the stages, and inside matching and result building. A cancelled run returns nothing.

A value that can't be read is not one of these. Its row is quarantined and the run goes on; see [Quarantine](#quarantine). `RunOptions` has no setting that stops a run at the first quarantined row.

## Four separate questions

A result answers four questions. Each has its own property, and they don't imply each other.

| Question | Property | Values |
|---|---|---|
| Did rows correspond across the two sides? | `ResultEntry.Alignment` | `Matched`, `Ambiguous`, `SearchIncomplete`, `LeftOnly`, `RightOnly` |
| How were rows grouped? | `ResultEntry.Composition` | `OneToOne`, `ManyToOne`, `OneToMany`, plus the flags `Package` and `LifecycleCollapsed`. Entries that aren't matched are `None`. |
| Do the compared values agree? | `FieldDiff.Outcome`, and `ResultEntry.Outcome` for the entry | `Exact`, `WithinTolerance`, `Break`. `NotCompared` when no comparison ran. |
| What happened to this input row? | `RowResult.Disposition` | `Matched`, `Ambiguous`, `SearchIncomplete`, `LeftOnly`, `RightOnly`, `Quarantined`, `Suppressed` |

`RowResult.Validity` adds a fifth, smaller question: was the row's input clean? It is `Valid`, `ValidWithWarnings` or `Invalid`.

## Matched doesn't mean balanced

Matching uses the keys a pass declares. Comparison runs afterwards, on every matched entry, over every field whose role is `Key` or `Economic`. Fields with the roles `Identity`, `Lifecycle`, `Package` and `Text` are never compared.

- **The entry outcome is the worst field outcome.** Any `Break` makes the entry a `Break`. Otherwise any `WithinTolerance` makes it `WithinTolerance`. Otherwise it is `Exact`.
- **`Diffs` lists only the fields that differ.** A field that is `Exact` or `NotCompared` is left out, so an `Exact` entry has an empty list.
- **Only matched entries are compared.** Every other entry, ambiguous and incomplete ones included, has the outcome `NotCompared` and an empty `Diffs`.

```csharp
var breaks = result.Entries.Where(entry => entry is { Alignment: Alignment.Matched, Outcome: FieldOutcome.Break });
```

The [README example](../../README.md#10-fallback-match-when-the-reference-is-missing) shows this: C-1003 matches T-5003 on its trade reference, but its quantity and net amount break.

### How a field is compared

| Field type | Comparison |
|---|---|
| `Decimal` | Both values are rounded to the field's `scale` with the profile's midpoint rule. The delta is right minus left. A tolerance then decides between `WithinTolerance` and `Break`. |
| `Date` | The delta is in days. Only a `days` tolerance allows a gap. |
| `Symbol`, `Identifier`, `Text` | Ordinal equality. No tolerance applies. |

- **Tolerances are inclusive.** A delta exactly equal to the bound is `WithinTolerance`.
- **Rounding comes first.** At scale 2, 10.004 and 10.006 become 10.00 and 10.01, so the delta is 0.01.
- **A relative bound** is a fraction of the larger of the two absolute values.
- **A tolerance `when`** must hold on both sides. If it fails on either side, any difference in a decimal or date field is a `Break`.
- **`applicableWhen`** skips the field, as `NotCompared`, only when it fails on both sides.
- **`FieldDiff.Tolerance`** names the tolerance kind declared for the field, such as `Exact`, `Absolute` or `Days`. It names the declared kind even when the tolerance didn't apply, for example because its `when` failed.

The comparison code is [FieldDiffer.cs](../src/RecDiffy/Diff/FieldDiffer.cs). The inclusive bound is tested by `Keeps_an_accrued_delta_inside_an_inclusive_absolute_tolerance` in [DiffTests.cs](../src/RecDiffy.Tests/DiffTests.cs) and `Breaks_an_accrued_delta_just_outside_the_tolerance` in [VerificationTests.cs](../src/RecDiffy.Tests/VerificationTests.cs).

### Grouped entries

A `ManyToOne` or `OneToMany` entry compares one combined row against the single row on the other side. `result.Projection(entry.Id, side)` returns the combined row.

- **Compared decimals are summed** over the many side, then rounded to scale. The pass's `block` fields are the exception: they are equal by construction, so they aren't summed.
- **Every other field** keeps its value when all members agree. When members disagree, the value is unknown, with a `MembersDisagree` warning if the run uses the field.

### Attributed differences

The trading pack registers attributions that explain one field's difference by another's. For example, `trading.netCash` checks whether a net cash difference follows from the quantity, price, accrued and fee differences.

- **An explained field takes its roots' outcome.** If the quantity breaks and net cash moves only because of it, net cash is a `Break` too.
- **An explanation needs every input accepted.** If an input differs and the profile did not accept the difference, the field keeps its measured outcome. If an input is unknown, format version 2 gives `Unresolved` with the cause `AttributionInputUnknown`, and format version 1 keeps the measured outcome. See [Attributions](PROFILES.md#attributions).
- **`FieldDiff.AttributedTo`** names the root fields, so a report can show the root break once and the consequences beside it.

#### Format version 1 results that changed

A profile of format version 1 keeps its plan, its hash and every result, with one exception. The exception is a rule. The cases listed after it are examples of the rule, not a complete list: the rule decides, not the list.

**The rule.** In format version 1, `trading.netCash` still runs the arithmetic of the release before the read contract. Where that arithmetic explained a net cash difference, format version 1 now asks whether the explanation is available. If it is not, and the field's own tolerance does not accept the difference, net cash is a `Break` with no attribution. The release gave `WithinTolerance`, attributed to the roots that moved. Two phrases in that sentence have a fixed meaning, and each is something you can observe in your own profile and results:

- **The field's own tolerance does not accept the difference** means that net cash would be a `Break` if it had no `attributed`. With no `tolerance` beside `attributed`, no difference is accepted. A `tolerance` written beside `attributed` (absolute, relative, or both) accepts a difference inside its bound, but only when its own `when`, if it has one, holds on both rows of the entry. When that `when` does not hold on one of the rows, the tolerance accepts nothing, and a difference inside its number is not accepted either. (Format version 1 has no condition that cannot be decided: an `equals` or `in` on a blank or missing field does not hold, and a tolerance's `notEquals` needs a field that holds a value.)
- **A row** is the row the entry compares, as the result reports it (`IReconciliationResult.Projection`). For an entry of one row against one row, that is the row. For an entry that combines several rows on a side (`match.groupSum`), it is the combined row, not the members one by one. A field the members disagree on is not established, and neither is a sum with an empty member after a valued one. In format version 1 a sum whose first member (the one with the lowest row key) is blank still reads as a blank that the source states, as it always did.

Nothing else changes:

- A difference that the field's own tolerance accepts keeps the outcome the release gave, with the roots it named. That outcome can itself be a `Break`, when a root breaks.
- A net cash field that the release gave as a `Break` (a root broke, no root moved, or a term is declared with a role other than `Key` or `Economic` or is not declared) is unchanged, roots included.
- A result is never more favourable than the release gave, and where its outcome is the same, every other part of the result is the same too.

The explanation is available only when every input it reads is established and the inputs agree. The inputs are the four terms (`Quantity`, `Price`, `Accrued`, `Fees`) and the two selectors (`AssetClass`, `Side`).

- **A term is established on a row** when it holds a decimal number that a rule wrote, or a blank that the source states. It is not established when the profile declares the field but no rule wrote it on that row (the `when` of its rule was false, or a derive rule did not run). It is not established when the rule that tried left it empty, whatever the reason: the source has no such column, the rule erased it, the value could not be read, or `fees.inferFromNet` could not infer the fee. It is not established when the profile declares it with a type other than `Decimal` and the row holds a value in it, because the release read that as 0. A blank in a field of another type is still a blank the source states. A term the profile does not declare is read as a stated blank.
- **A term the entry does not compare** (exempt by `applicableWhen`, declared with a role other than `Key` or `Economic`, or not declared) has the same amount on both rows, a stated blank counting as 0. A term the entry compares needs nothing more than to be established: when it is a `Break`, net cash keeps the `Break` and names the roots, as before.
- **`AssetClass` is established on both rows, with the same text, and the text is one the formula prices:** `Bond`, `Equity`, `Forward`, `Swap` or `Corporate`. A profile that does not declare `AssetClass`, a value that no rule wrote on the row or that a rule left empty (a column the source lacks included), a blank on both rows, a blank on one row only, a different text, or any other text, leaves the explanation unavailable.
- **`Side` is established on both rows with the same text** (a text the pack does not know signs the fee as a buy), **or is a blank the source states on both rows, or is not declared, and the fee is the same on both rows.** No sign can be given to a fee that moved. A different text, a blank on one row only, or a value that no rule wrote or that a rule left empty, leaves the explanation unavailable, whether or not the fee moves.

These cases are examples of the rule. Each one is a net cash difference that the release explained, with an explanation that is unavailable, so the field was `WithinTolerance` and is now a `Break` with no attribution.

- **Accrued differs between the sides** (for example 5 and 15), each side exempt by `applicableWhen`, and the fee within tolerance. So does a fee that is exempt the same way and differs (for example 0.00 and 0.50).
- **An equity's accrued is blank on one side and 5.00 on the other**, exempt, and the fee moves.
- **Asset class blank on both sides**, price within tolerance, because an empty asset class is never priced.
- **Asset class Equity on one side and Bond on the other**, or Equity on one side and blank on the other, price within tolerance, because the selector must be the same on both sides.
- **Side BUY on one side and SELL on the other**, or BUY on one side and blank on the other, whether or not the fee moves, because the selector must be the same on both sides.
- **Side blank on both rows and the fee moves**, because no sign can be given to a fee that moved.
- **The profile declares no `AssetClass`**, price within tolerance, because a field the profile does not declare is not part of the reconciliation, and an asset class that is not there is never priced per unit.
- **`AssetClass` is declared, but no rule wrote it on the row** (the `when` of its rule was false there, on one side or both, or two rules with exclusive conditions did not reach it), because a selector no rule wrote is unknown, and an unknown is never read as a default.
- **`Side` is declared, but no rule wrote it on the row**, whether or not the fee moves, for the same reason.
- **The profile declares no `Side` and the fee moves**, because no sign can be given to a fee that moved. A fee that does not move is explained as before.
- **A compared accrued or fees that no rule established on the row.** Either no rule wrote the term on the row (the `when` of its rule was false there), or its rule left it empty, as `fees.inferFromNet` does for a corporate trade whose street fee cannot be inferred. The release read such a term as 0.
- **A compared quantity or price that no rule wrote on the row** (the `when` of its rule was false there). The release read it as 0.
- **An exempt accrued or fees that no rule wrote on the row.** The bullets above cover an exempt term that differs; this one holds nothing at all.
- **A term declared with a type other than `Decimal`**, for example a `Text` accrued of 5.00 on both rows. The release read the cell as 0 and explained net cash. A cell that is not a decimal is no amount.
- **A selector or a term whose rule reads a column the source does not have** (`AssetClass`, `Side`, or any term), whether or not the fee moves. A column the source lacks is not a blank that the source states.
- **A combined row that does not establish an input.** Two left rows against one right row through `match.groupSum`, where the left members disagree on `AssetClass`, or on `Side` while the fee moves, or where an exempt or compared `Accrued` sum has a blank second member after a valued first member, or where an exempt `Fees` is blank on the first member and 0.50 on the second against 0.50 on the right (the combined row reads a blank that the source states against 0.50). The release explained these differences, and the combined row does not establish what the explanation needs. Two members that are both blank in a term, against a blank on the right, are established, and are explained as before.
- **A tolerance whose own `when` does not hold.** A net cash `tolerance` of 6 beside `attributed`, with a `when` on a gate column, an unavailable explanation, and a difference of 1.00 on an entry where the gate is not met: net cash is a `Break`, because without `attributed` it would be one. On an entry where the gate is met, the tolerance accepts the difference and the release's outcome stays.

A net cash term that is not a compared field of the entry (declared with a role other than `Key` or `Economic`, or not declared) is a `Break` in format version 1, as it was.

[Issue73FormatOneDifferentialTests.cs](../src/RecDiffy.Tests/Issue73FormatOneDifferentialTests.cs) checks the rule itself, in both directions, and not the list. It runs a generated grid (over 280,000 net cash entries and 1,728 pro rata entries, in two cultures) through the registered attributions and through the ones that ran before. For each case it computes from the case's own data (what the profile declares, which rules wrote what on each row, and the values of the rows) whether the rule says the explanation is unavailable and whether the field's own tolerance accepts the difference, without asking the engine's gate. It fails on any result that is more favourable, on any attribution that differs where the outcome is the same, on any less favourable field that the rule does not account for (a net cash field the release explained, that its own tolerance does not accept, with an explanation the rule says is unavailable, that is now a `Break` naming no roots), and on the converse: a net cash field the release explained, that its own tolerance does not accept, with an explanation the rule says is unavailable, that is anything but a `Break` naming no roots. The examples above are labels. The grid must reach each on its own, with no other example present, but a result does not pass because it matches one. [Issue73FormatOneTwinTests.cs](../src/RecDiffy.Tests/Issue73FormatOneTwinTests.cs) checks the first of the two phrases above: for each example and each tolerance beside `attributed`, it runs the twin profile with no `attributed` and checks that net cash is a `Break` in the twin exactly where the rule says the tolerance does not accept the difference. [Issue73FormatOneGroupTests.cs](../src/RecDiffy.Tests/Issue73FormatOneGroupTests.cs) checks the second: hand-made trades of two left rows against one right row, the combined row the result reports for each, and the outcome and roots of the release beside the current ones.

The grid varies how each term is declared, compared and written (compared, exempt, declared with role `Identity`, not declared, written only when a condition holds, declared `Text`, read from a column the source lacks, inferred by `fees.inferFromNet`, explained pro rata), how `AssetClass` and `Side` are declared and written (written, not declared, written only when a condition holds, written by two rules with exclusive conditions, declared `Text`, read from a column the source lacks), the asset classes, sides, gates and amounts on the rows, the tolerance of the field (none beside `attributed`, an absolute one, an absolute one with a `when` on a gate column that holds on some entries and not on others, a relative one, an absolute or relative one), and the order the fields are declared in. The product of every declaration is too large to run, so part of the grid is a sample of it by a fixed stride. The grid does not cover: an entry that combines several rows (only the hand-made trades above do, and only two left rows against one right row through `match.groupSum`: none with three or more members, with several rows on the right, or with a package); a term or a selector of another type (`Date`, `Identifier`, a selector declared `Decimal` or `Date`); a tolerance `when` that is anything but an equality on a text field (`notEquals` and `in` are not generated); a profile built in code; or an attribution a caller registers.

No other format version 1 plan, hash, condition, route, source number or empty reason changed.

## Missing isn't zero

A value that isn't there stays unknown all the way through.

- **Reading.** A blank cell becomes null, with no diagnostic. A value that can't be read becomes null, with an `Invalid` diagnostic, and the row is quarantined. One rule differs: `date.parse` with `formatBy` reports even a blank as `DateParse` when the row's party has no date format.
- **Rules.** In format version 2 a rule that reads a field treats it as established only when it holds a value or is a blank the source states. A default, a fallback or a fill that a rule documents for a missing input applies to an open field only: a field for which the row holds no cell (no rule wrote it on that row), or whose cell is a blank the source states. It never applies to a cell that a rule wrote as empty, because that is a field a rule tried to write and could not establish, whatever reason the cell carries (erased, unreadable, a column the row lacks, a `when` that was unknown, or an input that was never written). What a rule derives from such a cell is unknown, and no alias or later rule fills it. Then the field the rule writes is unknown, with the reason the input holds nothing, and a compared field is `Unresolved`. `fees.inferFromNet` is the case: an accrued of zero on an `Equity` or a `Forward` stands for a blank accrued, not for an accrued that could not be read. A rule argument, a field a rule reads by a fixed name as text (`Side` and `AssetClass` for `fees.inferFromNet`) and an attribution selector, each read as text, are refused at compile when the profile declares the field Decimal or Date, because the text of such a field is not stable (`1` and `1.00`). An attribution beside a field that is not Decimal, and an attribution term that is not a Decimal field, are refused at compile, because a cell that is not a Decimal reads as 0. Format version 1 reads as it always did.
- **Matching.** A pass leaves a row out when any of its key fields is null. The row stays free for later passes. A group pass never treats a null amount as 0 (`Does_not_match_a_blank_or_invalid_quantity_as_zero` in [VerificationTests.cs](../src/RecDiffy.Tests/VerificationTests.cs)).
- **Comparing.** Null against null is `Exact`. Null against any value, 0 included, is a `Break`.
- **Combining.** One null member makes a group's sum null. One unknown leg makes a package's total unknown ([AdversarialPackageNullTests.cs](../src/RecDiffy.Tests/AdversarialPackageNullTests.cs)).
- **Overflow.** A sum past the decimal range is unknown too, with an `AggregateOverflow` warning.

When one side is null, `FieldDiff.Delta` is zero. Check `FieldDiff.Left.IsNull` and `FieldDiff.Right.IsNull` before you read the delta, and never total deltas across such rows.

The attributions follow the same rule. When `trading.netCash` checks whether the roots explain net cash, a blank that the source states counts as nothing added, and a value that is unknown is never read as 0: the explanation is unavailable, and in format version 2 the field is `Unresolved`. Each of those fields still compares as above.

When two rules write an empty value to one field of a row, format version 2 keeps the less favourable reason, whichever rule ran first: a blank the source states is the most favourable, and any unknown beats it. Format version 1 keeps the reason of the first write, as it always did.

## Ambiguity

An entry is `Ambiguous` when a pass found more than one way to match its rows and had no rule to choose. RecDiffy doesn't guess.

- **Pair passes** (`match.sharedRef`, `match.naturalKey`, `match.reducedKey`): a key has rows on both sides, and more than one row on at least one side.
- **Group passes** (`match.groupSum`): two subsets fit the same target, a subset would take only some of several rows with identical amounts, or two targets need the same row.

A row that is ambiguous in one pass can still be matched by a later pass. It is reported `Ambiguous` only when no pass commits it. The ambiguous rows share one entry, its trail records the verdict `Contest`, and each row's disposition is `Ambiguous`.

To resolve ambiguity, add a key field that tells the rows apart, or add a pass that runs earlier with a stricter key. The cases are in [CascadeTests.cs](../src/RecDiffy.Tests/CascadeTests.cs), for example `Leaves_a_one_to_many_key_ambiguous` and `Treats_a_partial_class_as_a_contest`.

## Incomplete search

`SearchIncomplete` means a group pass stopped before it reached a decision. The rows may match or may not. Don't report them as unmatched.

`entry.Explanation.Trail[0].Detail` gives the reason:

- **`BlockTooLarge`:** the component had more rows on the many side than `limits.maxBlockItems`, or more target rows than `limits.maxTargetsPerComponent`. It was never searched.
- **`BudgetExhausted`:** the search used `limits.maxNodesPerTarget` nodes without finishing.

Narrow the pass's `block` first. Raise the limits only if the block is right, because the search cost grows quickly with block size. See [Search limits](PROFILES.md#limits-search-limits).

## Quarantine

A quarantined row has input that RecDiffy can't trust. It is never matched or compared.

- **Why:** any diagnostic with severity `Invalid`, such as `DecimalParse`, `MissingKey`, `DuplicateConflict` or `MissingLifecycleTarget`. The full list is in [PROFILES.md](PROFILES.md#run-diagnostics).
- **What you see:** `Disposition` is `Quarantined`, `Validity` is `Invalid`, `EntryId` is null, and `Diagnostics` names the cause.
- **Warnings don't quarantine.** A row with only warnings, such as `DuplicateRowCollapsed`, is matched normally. Its validity is `ValidWithWarnings`.
- **Quarantine wins.** A row that is both invalid and suppressed, or invalid and part of a match, is reported `Quarantined`.

Each `Diagnostic` has a `Code`, a `Severity`, the `RuleId` that raised it, and, when there is one, the `Field` it concerns and the `RawText` involved. The sample [ResultReading.cs](../src/RecDiffy.Samples/ResultReading.cs) shows a row quarantined for `MissingKey`.

## Suppression

When a profile declares lifecycle consolidation for a side, cancels and corrections on that side are collapsed before matching. Only the surviving row of each chain is matched. The rows it replaced are suppressed, and `RowResult.Suppression` says why:

| Reason | Meaning |
|---|---|
| `Superseded` | This row didn't survive its chain: a later correction replaced it, or a cancel removed it while another event survived. |
| `CancelEvent` | This row is a cancel, in a chain that still has a survivor. |
| `FullyCancelled` | Every event in the chain was cancelled, so nothing survived. |

- **A superseded row or cancel event** links to the survivor's entry through `EntryId`, so you can trace a match back to every event behind it.
- **A fully cancelled row** has no entry.
- **The survivor's entry** has the `LifecycleCollapsed` composition flag.
- **A broken chain** is quarantined, not suppressed. See `LifecycleConflict`, `LifecycleCycle`, `MissingLifecycleTarget` and `ChainMemberQuarantined` in [PROFILES.md](PROFILES.md#run-diagnostics).

The behaviour is in [Consolidation.cs](../src/RecDiffy/Consolidation/Consolidation.cs) and tested in [LifecycleTests.cs](../src/RecDiffy.Tests/LifecycleTests.cs).

## Provenance

Every number in a result can be traced back to its input.

- **`SourceRef`** identifies an input row by side, row key and position. `Source` is the side name, `left` or `right`, not the name you pass to `RecordSources`. `Ordinal` is the row's position in its source.
- **`ResultEntry.Id`** is a hash of its members' sides and row keys. It doesn't depend on row order or position, so the same rows get the same id in every run (`Keeps_the_group_id_when_the_rows_are_swapped` in [DiffTests.cs](../src/RecDiffy.Tests/DiffTests.cs)).
- **`ResultEntry.PathId`** is the path that handled the rows.
- **`Explanation.CommittedBy`** names the pass that decided the entry: the pass that matched it, or the pass that found it ambiguous or stopped its search. Check `Alignment` before you read it as a match ([#258](https://github.com/m-vaysman/recdiffy.net/issues/258)).
- **`Explanation.Trail`** records the pass, its verdict (`Committed`, `Contest`, `SearchIncomplete` or `NoCandidate`), the key, the rows, and a detail code. The key is the value form a person can read, not the matcher's internal key: a pass on the field `Ref` shows `T-1`, and a pass on two fields shows their values in key order joined by ` · `, such as `T-1 · 2026-11-05`. A committed group pass keys on its target row's row key. An ambiguous entry's trail has no key today ([#257](https://github.com/m-vaysman/recdiffy.net/issues/257)). `Explanation.Hints` is always empty in this version.
- **`result.Raw(row, column)`** returns a source cell as text. `result.Canonical(row)` returns the row's values after normalization. `result.Trace(row)` lists each rule that wrote a field, with the raw and canonical text.
- **All three read the row after consolidation,** which is not always the row as it was read. For a leg of a package, they read the package's combined item, not the leg: every leg returns the same values, and `Raw` returns only the cells every leg holds the same, and null for the others. Identical copies of one row key read the one row they were collapsed into. Every other row reads as itself. That includes each row of a lifecycle chain: the survivor and the rows it replaced each return their own values.
- **They don't return a group's combined row.** For a `ManyToOne` or `OneToMany` entry, each member still reads as itself. `result.Projection(entry.Id, side)` returns the combined row that was compared.
- **`result.Run`** records the profile hash, the reference data id and hash, and each side's culture, so you can tell which configuration produced the result.

Rows that no route accepts get their own `LeftOnly` or `RightOnly` entry with an empty `PathId`, a `NoCandidate` trail step from `route`, and the detail `Unrouted` ([RunSummaryAccountingTests.cs](../src/RecDiffy.Tests/RunSummaryAccountingTests.cs)). An unmatched row that a pass saw but couldn't pair has an empty trail.

## Counting

`RunSummary` mixes two units. Keep them apart in reports.

| Count | Unit | What it counts |
|---|---|---|
| `Matched` | entries | Entries with alignment `Matched`. |
| `Exact`, `WithinTolerance`, `Break` | entries | Matched entries by outcome. |
| `LeftOnly`, `RightOnly` | entries | Unmatched entries. Each holds one row after consolidation: a single input row, or the identical copies or package legs it stands for. |
| `Ambiguous`, `SearchIncomplete` | entries | Clusters. Each can hold many rows. |
| `Quarantined`, `Suppressed` | rows | Input rows with that disposition. |

As the [README](../../README.md#understand-the-result) notes, one matched entry can account for several input rows. To count rows by outcome, group `result.Rows` by `Disposition`.

## Before you publish a report

- **Count rows and entries separately.**
- **Show `Ambiguous` and `SearchIncomplete` apart from unmatched rows.** They mean "not decided", not "no counterpart".
- **Show quarantined rows with their diagnostics.** They were never compared.
- **Check `IsNull` before reading a delta.**
- **Record `result.Run`** next to the report, so it can be reproduced.
