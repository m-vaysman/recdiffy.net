# Verified Reference Examples (v2.2)

The C# below uses `<Nullable>enable</Nullable>`, no null-forgiving operators (`!`), and no third-party DI packages. Some examples name supporting types they do not show (for example `Money`); Section 6 is an excerpt of a shipped class.

## 1. Closed Union with True Compile-Time Exhaustive `Match`

```csharp
// Contracts/RolloverContracts.cs
public sealed record RolloverInput(
    DateOnly CurrentMaturity,
    int RollDays,
    Money Principal,
    BasisPoints FeeRate);

// True compile-time exhaustiveness on .NET 8-10:
// Adding a 3rd sealed subtype forces a compile error on that subtype AND every Match caller.
public abstract record RolloverOutcome
{
    private RolloverOutcome() { }

    public abstract TResult Match<TResult>(
        Func<Rolled, TResult> onRolled,
        Func<Rejected, TResult> onRejected);

    public sealed record Rolled(DateOnly NewMaturity, Money Fee) : RolloverOutcome
    {
        public override TResult Match<TResult>(
            Func<Rolled, TResult> onRolled,
            Func<Rejected, TResult> onRejected) => onRolled(this);
    }

    public sealed record Rejected(string Reason) : RolloverOutcome
    {
        public override TResult Match<TResult>(
            Func<Rolled, TResult> onRolled,
            Func<Rejected, TResult> onRejected) => onRejected(this);
    }
}

// Contracts/IRolloverCalculator.cs
// Shown as the given contract the template below refers to. Per SKILL.md Section 2, pure logic like this
// is normally a static method; an interface needs an I/O boundary, a volatile dependency, or real
// polymorphic variation.
public interface IRolloverCalculator
{
    /// <summary>
    /// Computes the next maturity date and rollover fee, or rejects non-positive roll windows.
    /// </summary>
    RolloverOutcome Calculate(RolloverInput input);
}
```

### `CONTRACT_BLOCKED` Escalation Template

For a contract you were given and may not change. Here `RolloverInput`, `IRolloverCalculator` and `RolloverContractTests` arrived with the ticket; you did not write them.

```text
CONTRACT_BLOCKED:
- Symbol: Contracts/IRolloverCalculator.cs -> IRolloverCalculator.Calculate(RolloverInput)
- Blocker: Spec Section 4.1 requires holiday-calendar adjustment for maturity dates, but RolloverInput does not supply an IHolidayCalendar or resolved business-day table, and core logic cannot perform I/O.
- Smallest contract change needed: Add `IReadOnlySet<DateOnly> Holidays` to `RolloverInput` (fetched by the caller at the edge) and update `RolloverContractTests` accordingly.
- Already on the branch: nothing (no workaround edits).
```

## 2. Validated Value Objects (`Isin`, `BasisPoints`, `RetryBudget`)

```csharp
using System.Diagnostics.CodeAnalysis;

public sealed record BasisPoints
{
    public decimal Value { get; }
    private BasisPoints(decimal value) => Value = value;

    public static BasisPoints Create(decimal value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        return new BasisPoints(value);
    }

    public decimal ToFraction() => Value / 10_000m;
}

public sealed record Isin
{
    public string Value { get; }
    private Isin(string value) => Value = value;

    public static Isin Parse(string raw) =>
        TryParse(raw, out var result)
            ? result
            : throw new ArgumentException($"Invalid ISIN: '{raw}'", nameof(raw));

    public static bool TryParse(string? raw, [NotNullWhen(true)] out Isin? result)
    {
        result = null;
        if (raw is not { Length: 12 }) return false;

        var normalized = raw.ToUpperInvariant();
        if (!char.IsAsciiLetterUpper(normalized[0]) || !char.IsAsciiLetterUpper(normalized[1]))
            return false;
        if (!char.IsAsciiDigit(normalized[11]))
            return false;

        for (var i = 2; i < 11; i++)
        {
            if (!char.IsAsciiLetterUpper(normalized[i]) && !char.IsAsciiDigit(normalized[i]))
                return false;
        }

        if (!PassesIso6166Checksum(normalized)) return false;

        result = new Isin(normalized);
        return true;
    }

    private static bool PassesIso6166Checksum(string isin)
    {
        Span<int> digits = stackalloc int[24];
        var len = 0;

        foreach (var ch in isin)
        {
            if (char.IsAsciiDigit(ch))
            {
                digits[len++] = ch - '0';
            }
            else
            {
                var expanded = ch - 'A' + 10;
                digits[len++] = expanded / 10;
                digits[len++] = expanded % 10;
            }
        }

        var sum = 0;
        var doubleNext = false;
        for (var i = len - 1; i >= 0; i--)
        {
            var d = doubleNext ? digits[i] * 2 : digits[i];
            if (d >= 10) d -= 9;
            sum += d;
            doubleNext = !doubleNext;
        }

        return sum % 10 == 0;
    }
}

// Private constructor + get-only property blocks both new RetryBudget(-1) and `with { Remaining = -1 }`
public sealed record RetryBudget
{
    public int Remaining { get; }
    private RetryBudget(int remaining) => Remaining = remaining;

    public static RetryBudget Create(int remaining)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(remaining);
        return new RetryBudget(remaining);
    }

    public (bool Consumed, RetryBudget Next) TryConsume() =>
        Remaining > 0
            ? (true, new RetryBudget(Remaining - 1))
            : (false, this);
}
```

## 3. Standalone DI Composition Test Proving Decorator Execution Order

Uses vanilla `Microsoft.Extensions.DependencyInjection` (no Scrutor or external decorator library required) and explicit `new[]` to avoid xUnit collection-expression overload ambiguity:

```csharp
[Fact]
public async Task Container_Executes_Retry_Outside_Audit_Outside_Core()
{
    var trace = new List<string>();
    var services = new ServiceCollection();

    services.AddSingleton<TracingCoreSender>(_ => new TracingCoreSender(trace));
    services.AddSingleton<IAuditLog>(_ => new TracingAuditLog(trace));
    services.AddSingleton<TimeProvider>(TimeProvider.System);

    // Explicit vanilla DI decorator chain: Retrying -> Audited -> Core
    services.AddSingleton<INoticeSender>(sp =>
        new RetryingNoticeSender(
            new AuditedNoticeSender(
                sp.GetRequiredService<TracingCoreSender>(),
                sp.GetRequiredService<IAuditLog>(),
                sp.GetRequiredService<TimeProvider>()),
            trace));

    using var provider = services.BuildServiceProvider(
        new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

    await provider.GetRequiredService<INoticeSender>()
        .SendAsync(TestNotices.Sample, CancellationToken.None);

    Assert.Equal(
        new[] { "Retry:Start", "Core:Send", "Audit:Record", "Retry:Complete" },
        trace);
}
```

## 4. Clean Seams vs. Anti-Patterns (ISP, Pure Static Core, Consistent Value Objects)

```csharp
// ILLEGAL: Fat interface + IQueryable/List leakage + Default Interface Method (DIM)
public interface IOrderService
{
    IQueryable<OrderEntity> QueryOrders();
    Task<List<FeeLine>> CalculateFeesAsync(OrderContext ctx, CancellationToken ct);
    Task SubmitAsync(OrderContext ctx, CancellationToken ct);
    bool IsHighValue(OrderEntity o) => o.Notional > 1_000_000m; // DIM silently bypasses decorators
}

// LEGAL: Narrow role interfaces at I/O edges + pure static core using validated BasisPoints
public interface IOrderReader
{
    Task<OrderSnapshot?> GetByIdAsync(OrderId id, CancellationToken ct);
}

public interface IOrderSubmitter
{
    Task<SubmitResult> SubmitAsync(SubmitOrderCommand command, CancellationToken ct);
}

public sealed record FeeSchedule(BasisPoints Rate);

public static class FeeCalculator
{
    /// <summary>
    /// Computes itemized fee lines for a batch of fills under the supplied fee schedule.
    /// </summary>
    public static ImmutableArray<FeeLine> Calculate(
        IReadOnlyList<Fill> fills,
        FeeSchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(fills);
        ArgumentNullException.ThrowIfNull(schedule);

        return [.. fills.Select(f =>
            new FeeLine(f.FillId, f.Quantity.Value * f.UnitPrice.Amount * schedule.Rate.ToFraction()))];
    }
}
```

## 5. PR Description Templates (`DEFECT`, `EXTEND`, `CHANGE`)

### `DEFECT` Template
```text
- Ticket type: DEFECT
- Defect proofs:
  - Observed: FeeCalculator.Compute returns -5.00m when rebate (15m) exceeds gross fee (10m).
  - Authoritative intended behavior: Spec Section 3.2 ("Net fee is floored at 0.00").
  - Repro: FeeCalculatorTests.RebateExceedsGross failed (-5.00m != 0.00m) prior to fix.
  - Scope: FeeCalculator.Compute + 1 copied helper sibling.
- Cause: FeeCalculator.Compute subtracted rebate from gross without flooring at 0m.
- Siblings fixed: BatchFeeCalculator.ComputeRow (copies kept separate per rules).
- Copies examined and ruled out: AdjustmentCalculator.Compute (credits are intentionally negative).
- Caller double-corrections removed: Removed Math.Max(0m, ...) clamp in SettlementExporter.BuildLine.
- Docs: none affected.
- Regression assertions changed: FeeCalculatorTests.RebateExceedsGross (-5.00m -> 0.00m). Acceptance tests untouched.
- Expected values: from Spec Section 3.2 (floor at 0.00).
- Database impact: None.
- Cross-PR impact: None.
- Tests run: `dotnet test Solution.sln -c Release`, unit + integration (0 skipped).
- Defects found: None.
```

### `EXTEND` Template
```text
- Ticket type: EXTEND
- New files: src/Web/Services/AuditedNoticeSender.cs, tests/Unit/AuditedNoticeSenderTests.cs
- Additive edits to shipped types: none (the registrations below use an existing seam).
- Docs: README.md ("Notices" section) updated.
- Registrations changed:
  - src/Web/Program.cs: wrapped INoticeSender with AuditedNoticeSender
  - src/Worker/Program.cs: wrapped INoticeSender with AuditedNoticeSender
- Registrations left alone:
  - src/Terminal/TerminalComposition.cs (offline mode): no audit sink in offline mode per ticket
- Linked .csproj entries added: src/Worker/Worker.csproj (<Compile Include="..\Web\Services\AuditedNoticeSender.cs" Link="..." />)
- Composition test: NoticeCompositionTests.Container_Executes_Audit_Outside_Core passes.
- Expected values of new tests: worked by hand from the ticket's two scenarios.
- Cross-PR impact: None.
- Tests run: `dotnet test Solution.sln -c Release`, unit + integration + terminal (0 skipped).
- Defects found: None.
```

### `CHANGE` Template
```text
- Ticket type: CHANGE
- Missing seam justification: OrderWorkflow directly instantiates `new SmtpNoticeSender()`, leaving no external seam to inject audit logging.
- Authorized types modified: src/Core/OrderWorkflow.cs (injected INoticeSender via constructor).
- Registrations changed: none (INoticeSender is already registered in src/Web/Program.cs and src/Worker/Program.cs).
- Composition test: OrderWorkflowCompositionTests.Container_Resolves_OrderWorkflow_With_Sender passes.
- Docs: none affected.
- Assertions changed: OrderWorkflowTests.Ctor_RequiresSender updated for new constructor parameter. Acceptance tests untouched.
- Expected values of new tests: worked by hand.
- Extract-only moves: none. Deviations from approved design: none.
- Cross-PR impact: None.
- Tests run: `dotnet test Solution.sln -c Release`, unit + integration (0 skipped).
- Defects found: None.
```

## 6. Additive Edit vs. `CHANGE` (v2.2)

Ticket: "support partial principal paydowns". No seam fits, so the shipped `FixedRateBond` gets an additive edit: a new overload, a new property, and one guard. The new logic lives in a new file.

```csharp
public sealed class FixedRateBond
{
    // Shipped constructor: untouched.
    public FixedRateBond(decimal faceAmount, decimal annualRate, DateOnly issueDate, DayCountConvention convention)
    { /* ... as shipped ... */ }

    // ADDED: a new overload that no existing call site binds to; it validates and stores the new input.
    public FixedRateBond(decimal faceAmount, decimal annualRate, DateOnly issueDate, DayCountConvention convention,
        IReadOnlyList<Paydown> paydowns)
        : this(faceAmount, annualRate, issueDate, convention)
    {
        ArgumentNullException.ThrowIfNull(paydowns);
        if (paydowns.Any(p => p.Amount <= 0m || p.Date <= issueDate))
        {
            throw new ArgumentOutOfRangeException(nameof(paydowns));
        }

        Paydowns = [.. paydowns.OrderBy(p => p.Date)];
    }

    // ADDED: a new property; empty unless the new overload was used.
    public ImmutableArray<Paydown> Paydowns { get; } = [];

    public decimal AccruedInterest(DateOnly settlement)
    {
        DateOnly periodStart = PeriodStartFor(settlement);                                           // shipped
        if (!Paydowns.IsEmpty) return PaydownAccrual.Interest(this, periodStart, settlement);        // ADDED: the one guard
        return FaceAmount * AnnualRate * DayCount.YearFraction(periodStart, settlement, Convention); // shipped
    }
}
```

Why it qualifies: the guard tests only the new input (`Paydowns`), sits after the shipped statement whose result it reuses, and no shipped line changed. `PaydownAccrual.Interest` calls the shipped `DayCount.YearFraction` and repeats no shipped loop or validation rule. PR description: `Additive edits to shipped types: FixedRateBond (new constructor overload, Paydowns property, one guard in AccruedInterest)`.

Three edits that are **not** additive. Each stops with `The seam is missing.` unless noted:

```csharp
// 1. A guard on a value callers could already pass. It changes existing behavior, so it is not new input.
//    If main is wrong today, this is a DEFECT with its four proofs (SKILL.md Sections 1 and 3); otherwise it needs a CHANGE.
if (IssueDate.Day > 28) return MonthEndSchedule.CouponDates(this);

// 2. New code that repeats a shipped loop with a variation. A later "rate steps" ticket would have to copy the
//    piece-splitting loop inside PaydownAccrual.Interest. That needs an extract-only move, which needs a CHANGE or
//    CONSOLIDATE ticket or the owner's approval (SKILL.md Section 2).
if (!RateSteps.IsEmpty) return RateStepAccrual.Interest(this, periodStart, settlement);   // contains a second copy of the loop

// 3. A new leaf on a closed union. Match gains a required parameter, so every override and every caller is rewritten.
public sealed record Deferred(DateOnly Until) : RolloverOutcome { /* ... */ }   // nested inside RolloverOutcome
```
