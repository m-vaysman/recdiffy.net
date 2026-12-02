---
name: csharp-seam-architecture
description: Portable multi-agent engineering governance, Felleisen data-first seam architecture, and functional C# discipline to deter whack-a-mole regressions, protect clean seams, make illegal states unrepresentable, and maximize parallel agent throughput. Use whenever triaging tickets, designing seams/skeletons, implementing .NET/C# code, or reviewing PRs.
---

# C# Seam Architecture & Multi-Agent Engineering Skill (v2.1)

Read this file completely before editing code (one-line edits to shared code are the primary entry point for whack-a-mole regressions). Consult `examples.md` when designing a new seam, writing a Felleisen skeleton, or filling out a PR template.

> **Enforcement boundary:** Prompt rules define the engineering contract and deter drift; hard enforcement (write-set checks and held-back acceptance tests) must run outside the implementer's control in CI, branch protection, or an orchestrator.

## 0. Repository Overrides (Check Repo `AGENTS.md` / `CLAUDE.md` First)

* **Target C# / .NET:** Read from `Directory.Build.props`, falling back to `.csproj` and `global.json` (default: .NET 8–10 LTS / C# 12–14, or .NET 11 / C# 15 if configured).
* **Build command:** `dotnet build <Solution> -c Release` — zero *new* warnings; never suppress warnings with `NoWarn` or `#pragma`.
* **Test commands:** Run full unit and integration/DB suites (isolate Docker Compose run IDs and DB ports when running beside other agents).
* **Base branch:** `main` — never push directly, tag, force-push/rebase shared branches, or merge your own PR.
* **Composition roots & migrations:** Check all host DI registration files, linked `.csproj` entries, and append-only migration folders.

## 1. Authority, Vocabulary & Source of Truth

* **Shipped / Closed / Locked:** Code on `main`. Closed to *new behavior*, never closed to verified *defect* repair.
* **Clay:** Code created only on your current feature branch.
* **Spec:** Ticket acceptance criteria plus any document named as its spec. Specs outrank code; if code disagrees with a spec outside your ticket scope, stop and report.
* **Docs vs. Code:** Check tests, migrations, and tickets to determine which is wrong. Fix wrong docs; report wrong code—never rewrite docs to match defective code.

### Ticket Categories (Modification Rights)

Every ticket is one of four kinds. Decide from what `main` actually executes today, not polite ticket phrasing:

1. **`DEFECT`:** Existing shipped code receives the input and behaves wrongly. **No self-certified defects:** before editing locked code, document four proofs in the PR description: (a) currently observed behavior, (b) authoritative evidence of intended behavior (spec, ticket, or contract), (c) reproducible discrepancy, and (d) minimal modification scope. If intended behavior is unestablished, stop for owner approval—never use `DEFECT` to bypass `CHANGE`.
2. **`EXTEND` (Default):** New behavior added beside shipped code through existing seams.
3. **`CHANGE`:** Explicitly authorizes editing named shipped types when no usable seam exists.
4. **`CONSOLIDATE`:** Explicitly authorized architectural cleanup (merging accumulated decorators, retiring redundant adapters, extracting shared seams) with **zero observable behavior change**. Only executed when assigned—never opportunistically.

### Three-Tier Test Integrity (Mandatory)

| Test Category | Modification Authority |
|---|---|
| **Implementation unit tests** | Implementer |
| **Regression tests** | Implementer, only with explicit `old -> new` justification in the PR description |
| **Acceptance & contract tests** | **Read-only to implementer**; only the owner, Architect, or independent reviewer may alter them |

## 2. Two-Phase Felleisen Workflow (Architect -> Parallel Implementers)

Use this two-phase split for multi-file features, new seams, or parallel fan-out (skip for isolated single-file defect fixes):

### Phase 1 — Architect Agent (Skeleton PR, Zero Business Logic)
Deliver a compiling, zero-warning PR containing **only**:
1. **Data definitions & invariants:** Immutable input/output `sealed record`s, validated value objects, and closed `abstract record` unions so illegal states cannot be represented.
2. **Narrow seams & purpose statements:** Role interfaces (at I/O, external, or polymorphic boundaries) or `static` method signatures (for pure logic), each with a **one-line XML `<summary>` purpose statement** describing *what* it computes (never *how*).
3. **Compiling stubs / Step 4 templates:** Concrete classes wired in DI and `.csproj` links whose bodies throw `NotImplementedException` (or emit an empty `switch` / `Match` outline with `throw new NotImplementedException()` per case). Do not write internal helper logic.
4. **Failing contract/acceptance tests:** Worked input-output examples covering every union variant and boundary condition (failing *only* on `NotImplementedException`).
5. **Explicit `WRITE_SETS` table:** Exact `.cs` implementation file(s) and new unit test file assigned to each implementer.

### Phase 2 — Implementer Agent(s) (Logic Only)
* Contracts, interfaces, DI wiring, and acceptance tests are **read-only**. Edit only your assigned `WRITE_SETS` files.
* Replace `NotImplementedException` with clean functional C# logic; you own internal private helpers and local unit tests.
* **Escape hatch (`CONTRACT_BLOCKED`):** If a contract or signature makes a clean implementation impossible (e.g., missing `CancellationToken`, missing input field, contradictory test), **stop immediately** with zero workarounds and return `CONTRACT_BLOCKED:` naming the exact symbol, blocker, and smallest contract fix needed.

## 3. Parallel-Agent Coordination & Seam Discipline

### Working Beside Other Agents
* Inspect open PRs twice (at start and before opening your PR) for overlapping **types, registrations, DB functions, and reserved migration numbers**.
* If an open PR modifies a symbol you must edit, branch from it, open your PR as a **Draft**, and place `Depends on #<PR>` at the top. If two open PRs hold symbols you must edit, stop and report.
* Put new tests in new files. Commit unrelated bugs discovered along the way under `Defects found` (or as a skipped repro test naming the defect)—never fix them in an unrelated PR and never assert broken behavior.
* Skipped tests are not passed tests; report every suite run and skipped.

### Seam & Interface Rules
* **No 1:1 ceremony interfaces on pure logic:** Create interfaces only for I/O boundaries, volatile external dependencies, or genuine polymorphic variation. Keep pure deterministic logic in `static` methods or delegates.
* **No infrastructure leakage across seams (Mandatory):** Never expose `IQueryable<T>`, `DbDataReader`, `HttpResponseMessage`, or mutable ORM entities on domain seam signatures. Seams speak domain types and explicit result contracts.
* **No Default Interface Methods (DIMs) on seams (Mandatory):** DIMs silently bypass decorators. Evolve seams additively via a new narrow role interface.
* **Decorators are for cross-cutting plumbing only:** Use decorators for logging, auditing, retries, or caching—not to sneak domain rules around core logic. Escalate to `CHANGE` or `CONSOLIDATE` if more than **2 decorators** would stack on one interface.
* **Verify DI composition:** Any wiring or decorator change requires a composition test asserting resolved types, **actual decorator execution order**, and typed `AddHttpClient` resolution.
* **Missing seam:** If no seam exists, stop with no code edits and state `The seam is missing.` Propose splitting pure logic into static functions plus extracting one narrow role interface at the I/O edge—never propose mirroring a god class into an `ILegacyManager`.

## 4. Defect Repair (`DEFECT` & `REPLACE AND REPOINT`)

1. **Reproduce & prove:** Write a failing test through an existing entry point (or document manual repro) and satisfy the four defect proofs in Section 1. Never guess a fix without showing the exact failing lines and triggering input.
2. **Fix at the cause — never compensate elsewhere (Mandatory):** Edit only the defective members in the owning type. Never wrap a buggy dependency, add caller-side clamps/retries/defaults, or build a one-caller shim while leaving the shared type broken.
3. **Audit siblings across all layers:** Search other callers, copied private helpers, SQL migrations/functions, mirrored domain rules, and config defaults. Fix every true sibling in the same PR (list ruled-out copies with reasons; do not merge copies unless requested). **Remove existing caller workarounds** that would double-correct the fix.
4. **Unmasked-defect circuit breaker (Mandatory):** If an unrelated test fails because your fix stopped masking a *separate, pre-existing defect*, do not twist your fix to hide it again—stop and report both.
5. **Database defects (Mandatory):** Never edit shipped migrations. Add a new migration numbered above `main` and all open PRs, copying redefined functions from their highest-numbered prior migration. Update all C# callers/readers if signatures or nullability change, and state whether wrong rows may already exist.
6. **`REPLACE AND REPOINT`:** Use only when the entire approach of a seam-backed type is broken. Audit concrete-type leakage (`is`, `typeof`, reflection, serialization), implement the replacement in a new file, repoint all registrations/links/tests under the **same name/key**, prove full behavioral parity, and **delete the old type in the same PR** (never leave `[Obsolete]` classes behind).

## 5. Functional C# First: Mandatory Invariants vs. Engineering Preferences

Applies only to code you write for the ticket—**"while I am here" refactoring is strictly banned** (even on green clay). Preserve all non-defective observable behavior.

### Mandatory (Never Violate in Core Domain Logic)
* **Make illegal states unrepresentable:** Model mutually exclusive states as closed `abstract record` hierarchies (`private` base constructor + `sealed` subtypes)—never as status enums or boolean flag clusters beside nullable fields.
* **True compile-time exhaustiveness:**
  * On **.NET 8–10 (C# 12–14):** Declare `public abstract T Match<T>(...)` on the closed base record and `override` it in every `sealed` leaf so adding a new subtype breaks compilation at both the subtype and every caller. In `switch` expressions over enums, name every case and allow `_ =>` **only** to throw `UnreachableException`.
  * On **.NET 11 (C# 15):** Prefer C# 15 `union` types or `closed` hierarchies where the compiler enforces exhaustiveness directly.
* **Guard all domain value invariants at construction:** Validate in private constructors / factories (`ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException`). Never use `readonly record struct` where `default(T)` is an illegal state, and never bypass nullability with `!` (use `[NotNullWhen(true)]`).
* **Never assign to a primary constructor parameter.**
* **Deep immutability & pure core:** Never mutate caller-owned inputs or shared static state in core logic. Keep HTTP, DB, file I/O, logging, randomness, and `TimeProvider` at the outer shell; pass explicit `CancellationToken`.

### Engineering Preferences (Apply Judgment at Shells & Hot Paths)
* **Prefer narrow role interfaces** (typically 1–3 cohesive methods; a 4-method cohesive role is better than artificial splitting).
* **Prefer narrow inputs over god objects:** Pass only required fields/value objects rather than parent entities or `IConfiguration`. Wrap same-type primitive pairs (`decimal`/`decimal`) in value objects or an operation record so arguments cannot be swapped.
* **Prefer accept general, return specific immutable:** Accept `IReadOnlyList<T>` / narrow role interfaces without weakening domain value objects to raw primitives; return `ImmutableArray<T>`, `FrozenDictionary<K, V>`, or `sealed record` when materialized. *(Shell exceptions: lazy `IAsyncEnumerable<T>` / streaming for bounded-memory bulk pipelines, and observable mutable state in WPF/MVVM view models are legitimate.)*
* **Prefer primary constructors, pattern matching, switch expressions, `with` expressions, and named single-assignment stages.** Unobservable local mutation, loops, or spans are fine inside helpers when performance or stack safety justifies them.

## 6. Required PR Checklist

* **Ticket type:** `DEFECT`, `EXTEND`, `CHANGE`, or `CONSOLIDATE` (plus `Depends on #<PR>` if branched from an open PR).
* **Tests:** Exact commands/scripts run and any skipped tests.
* **Defects found & cross-PR impact:** Unrelated bugs/warnings noticed and any open PRs impacted by signature, type, or migration changes (or `none`).
* **If `DEFECT`:** Four defect proofs (observed, authoritative intended behavior, repro, minimal scope); siblings fixed + copies ruled out; caller double-corrections removed; updated surface callers; regression assertions changed (`old -> new`); DB functions redefined + source migration + wrong-row assessment.
* **If `EXTEND`:** Registrations changed vs. left alone (with reasons); linked `.csproj` entries; composition execution-order test confirmation.
* **If `REPLACE AND REPOINT`:** Why in-place repair was insufficient; all repointed sites; confirmation that existing tests pass and old type is deleted.
* **If `CHANGE` / `CONSOLIDATE`:** One-sentence justification (missing seam or consolidation scope) and modified assertions.
* **If blocked:** `The seam is missing.` or `CONTRACT_BLOCKED:` with exact symbol and minimal change needed (no code edits).
