# Verified Reference Examples (v2.1)

All C# examples below compile standalone under `<Nullable>enable</Nullable>` with zero null-forgiving operators (`!`), zero third-party DI packages, strict invariant enforcement, and zero repo coupling.

## 1. Felleisen Architect Skeleton + True Compile-Time Exhaustive `Match`

```csharp
// Contracts/RolloverContracts.cs (Read-only to Implementer)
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

// Contracts/IRolloverCalculator.cs (Read-only to Implementer)
// Use an interface only when polymorphic variation or DI substitution is needed;
// otherwise expose a pure static class with the same XML <summary>.
public interface IRolloverCalculator
{
    /// <summary>
    /// Computes the next maturity date and rollover fee, or rejects non-positive roll windows.
    /// </summary>
    RolloverOutcome Calculate(RolloverInput input);
}

// Core/RolloverCalculator.cs (Implementer's ONLY writable implementation file)
public sealed class RolloverCalculator : IRolloverCalculator
{
    /// <summary>
    /// Computes the next maturity date and rollover fee, or rejects non-positive roll windows.
    /// </summary>
    public RolloverOutcome Calculate(RolloverInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        throw new NotImplementedException();
    }
}

// AcceptanceTests/RolloverContractTests.cs (Read-only to Implementer)
public sealed class RolloverContractTests
{
    private readonly IRolloverCalculator _sut = new RolloverCalculator();

    [Fact]
    public void PositiveRollDays_ReturnsRolledWithComputedFee()
    {
        var input = new RolloverInput(
            new DateOnly(2026, 12, 1),
            RollDays: 30,
            Money.Usd(100_000m),
            BasisPoints.Create(25));

        var outcome = _sut.Calculate(input);

        var rolled = Assert.IsType<RolloverOutcome.Rolled>(outcome);
        Assert.Equal(new DateOnly(2026, 12, 31), rolled.NewMaturity);
        Assert.Equal(Money.Usd(250m), rolled.Fee);
    }

    [Fact]
    public void NonPositiveRollDays_ReturnsRejected()
    {
        var input = new RolloverInput(
            new DateOnly(2026, 12, 1),
            RollDays: 0,
            Money.Usd(100_000m),
            BasisPoints.Create(25));

        Assert.IsType<RolloverOutcome.Rejected>(_sut.Calculate(input));
    }
}
```

### Architect `WRITE_SETS` Handoff Table

```markdown
### WRITE_SETS
| Implementer | Allowed Implementation File(s) | Allowed New Unit Test File | Read-Only Dependencies |
|---|---|---|---|
| Agent A (Core) | `src/Core/RolloverCalculator.cs` | `tests/Unit/RolloverCalculatorTests.cs` | `Contracts/RolloverContracts.cs`, `Contracts/IRolloverCalculator.cs` |
| Agent B (Store) | `src/Infra/PostgresRolloverStore.cs` | `tests/Integration/PostgresRolloverStoreTests.cs` | `Contracts/IRolloverStore.cs`, `db/migrations/042_rollover.sql` |
```

### Implementer `CONTRACT_BLOCKED` Escalation Template

```text
CONTRACT_BLOCKED:
- Symbol: Contracts/IRolloverCalculator.cs -> IRolloverCalculator.Calculate(RolloverInput)
- Blocker: Spec Section 4.1 requires holiday-calendar adjustment for maturity dates, but RolloverInput does not supply an IHolidayCalendar or resolved business-day table, and core logic cannot perform I/O.
- Smallest contract change needed: Add `IReadOnlySet<DateOnly> Holidays` to `RolloverInput` (fetched by the caller at the edge) and update `RolloverContractTests` accordingly.
- Code edited: None.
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
- Regression assertions changed: FeeCalculatorTests.RebateExceedsGross (-5.00m -> 0.00m). Acceptance tests untouched.
- Database impact: None.
- Cross-PR impact: None.
- Tests run: Unit + Integration suites (0 skipped).
- Defects found: None.
```

### `EXTEND` Template
```text
- Ticket type: EXTEND
- New files: src/Web/Services/AuditedNoticeSender.cs, tests/Unit/AuditedNoticeSenderTests.cs
- Registrations changed:
  - src/Web/Program.cs: wrapped INoticeSender with AuditedNoticeSender
  - src/Worker/Program.cs: wrapped INoticeSender with AuditedNoticeSender
- Registrations left alone:
  - src/Terminal/TerminalComposition.cs (offline mode): no audit sink in offline mode per ticket
- Linked .csproj entries added: src/Worker/Worker.csproj (<Compile Include="..\Web\Services\AuditedNoticeSender.cs" Link="..." />)
- Composition test: NoticeCompositionTests.Container_Executes_Audit_Outside_Core passes.
- Cross-PR impact: None.
- Tests run: Unit + Integration + Terminal suites (0 skipped).
- Defects found: None.
```

### `CHANGE` Template
```text
- Ticket type: CHANGE
- Missing seam justification: OrderWorkflow directly instantiates `new SmtpNoticeSender()`, leaving no external seam to inject audit logging.
- Authorized types modified: src/Core/OrderWorkflow.cs (injected INoticeSender via constructor).
- Assertions changed: OrderWorkflowTests.Ctor_RequiresSender updated for new constructor parameter. Acceptance tests untouched.
- Cross-PR impact: None.
- Tests run: Unit + Integration suites (0 skipped).
- Defects found: None.
```
