---
name: csharp-seam-architecture
description: Portable engineering governance, seam architecture, and functional C# discipline to deter whack-a-mole regressions, protect clean seams, and make illegal states unrepresentable. The rules are the same whether one agent or several do the work. Use whenever triaging tickets, designing seams, implementing .NET/C# code, or reviewing PRs.
---

# C# Seam Architecture & Engineering Skill (v2.2)

Read this file completely before editing code (one-line edits to shared code are the primary entry point for whack-a-mole regressions). Consult `examples.md` when designing a new seam or filling out a PR template.

> **Scope:** This skill governs how software is constructed, not who constructs it. Every rule applies unchanged to one agent doing a whole ticket and to several agents sharing one. How work is divided among agents is an orchestration choice made outside this skill (`orchestration.md` describes one option; nothing here requires it).

> **Enforcement boundary:** Prompt rules define the engineering contract and deter drift; hard enforcement (checks that files you may not edit, such as given tests and shipped migrations, are unchanged, plus held-back acceptance tests) must run outside the control of whoever writes the code, in CI, branch protection, or an orchestrator.

## 0. Repository Overrides (Check Repo `AGENTS.md` / `CLAUDE.md` First)

* **Target C# / .NET:** Read from `Directory.Build.props`, falling back to `.csproj` and `global.json` (default: .NET 8–10 LTS / C# 12–14, or .NET 11 / C# 15 if configured).
* **Build command:** `dotnet build <Solution> -c Release` — zero *new* warnings; never suppress warnings with `NoWarn` or `#pragma`.
* **Test commands:** Run full unit and integration/DB suites (isolate Docker Compose run IDs and DB ports when other test runs share the machine).
* **Base branch:** `main` — never push directly, tag, force-push/rebase shared branches, or merge your own PR.
* **Composition roots & migrations:** Check all host DI registration files, linked `.csproj` entries, and append-only migration folders.

## 1. Authority, Vocabulary & Source of Truth

* **Shipped / Closed / Locked:** Code on `main`. Closed to *new behavior* except the pre-authorized additive edits below, never closed to verified *defect* repair.
* **Clay:** Code created only on your current feature branch. Code on an open PR you branched from is not yours: edit only what your ticket requires, and treat what that PR adds as a given contract (Section 2).
* **Spec:** Ticket acceptance criteria plus any document named as its spec. Specs outrank code; if code disagrees with a spec outside your ticket scope, stop and report.
* **Docs vs. Code:** Check tests, migrations, and tickets to determine which is wrong. Fix wrong docs; report wrong code—never rewrite docs to match defective code.

### Ticket Categories (Modification Rights)

Every ticket is one of four kinds. Decide from what `main` actually executes today, not polite ticket phrasing:

1. **`DEFECT`:** Existing shipped code receives the input and behaves wrongly. **No self-certified defects:** establish four proofs before editing locked code and record them in the PR description: (a) currently observed behavior, (b) authoritative evidence of intended behavior (spec, ticket, or contract), (c) reproducible discrepancy, and (d) minimal modification scope. If intended behavior is unestablished, stop for owner approval—never use `DEFECT` to bypass `CHANGE`.
2. **`EXTEND` (Default):** New behavior added beside shipped code through an existing seam; where no seam fits, through an additive edit (below).
3. **`CHANGE`:** Explicitly authorizes editing named shipped types when no usable seam exists. Only the ticket or the owner makes a ticket a `CHANGE`; never relabel your own ticket.
4. **`CONSOLIDATE`:** Explicitly authorized architectural cleanup (merging accumulated decorators, retiring redundant adapters, extracting shared seams) with **zero observable behavior change**. Only executed when assigned—never opportunistically.

### Additive Edits to Shipped Types (Pre-Authorized, Count as `EXTEND`)

When a ticket adds behavior and no seam fits, an edit to a shipped type needs no owner approval if **every** condition below holds. If one fails and the ticket is not already a `CHANGE` naming that type, stop with `The seam is missing.` (Section 2). These conditions do not govern `DEFECT` or `CONSOLIDATE` work, or composition-root registrations on an existing seam. `examples.md` Section 6 shows one additive edit and three that are not.

* **It only adds.** Each edit is one of these kinds, and a ticket may combine them:
  * *Enum member:* appended last (or given an explicit unused value), plus an explicit case at every place the repository branches on or enumerates that enum (`switch`, `if` chain, lookup table). Search for them: a `_ =>` or `default` arm hides a missed site from the compiler. A shipped `Enum.IsDefined` check that now accepts the new member is intended; leave it.
  * *New member:* a non-virtual overload, property, or method on a concrete class or struct that no existing call site binds to and that does not override, hide, or implement anything. Never on a shipped interface or abstract type (add a narrow role interface, Section 2), and never a property on a shipped `record` or serialized type.
  * *Optional parameter:* on a non-virtual method or constructor of a concrete class or struct. Its default reproduces today's behavior; the statements that validate and store it are part of the edit. Never on an interface, `abstract`, `virtual`, or `override` member, nor on the primary constructor of a shipped `record`.
  * *One guard per existing member:* `if (<new input present>) return <new code>;`, added as its own statement at the top of the member or between existing statements, after whatever the new code reuses. An expression-bodied member (`=> expr;`) may be given a block body to hold the guard if `expr` is unchanged and becomes the final `return expr;`.
* **The guard tests new input only.** New input is something no caller could express before this PR: a parameter, caller-set property, or enum member the PR itself adds. A member computed from existing values (`bool IsMonthEnd => IssueDate.Day > 28`), or a value or range of an existing parameter, field, or setting, is never new input.
* **The existing path keeps its text and meaning.** No existing statement, case, or rule is rewritten, reordered, removed, or wrapped in a new block. With the new input absent, behavior is identical.
* **It copies nothing** (one algorithm, one home: Section 2).
* **Every existing test passes unmodified.** If one fails, revert the edit and stop with `The seam is missing.`, stating what remains on the branch.
* **It is declared.** List each edit under `Additive edits to shipped types` in the PR description.

Never additive: a new leaf on a closed union (its `Match` signature changes for every override and caller); a new constructor or constructor parameter on a type the DI container activates (it can change which constructor runs and what is injected); a type or member known to be used by code outside this solution (a published package, another repository) or by an open PR you cannot branch from (Section 2), because those callers and `switch` sites are out of your reach.

### Test Integrity (Mandatory)

| Test Category | Modification Authority |
|---|---|
| **Tests you write for the ticket** | You |
| **Regression tests** (tests already on `main`, other than acceptance & contract tests) | Only with explicit `old -> new` justification in the PR description |
| **Acceptance & contract tests you did not write** (already on `main`, or given to you: with the ticket, by the owner or a reviewer, or on an open PR you depend on) | **Read-only to you**; only the owner or the test's author may alter them. If one blocks you, see `CONTRACT_BLOCKED` (Section 2) |

A test is an acceptance or contract test if the repository or the ticket marks it so (by project, folder, name, or trait); an unmarked test on `main` is a regression test.

**Expected values come from outside the code under test:** take them from the spec's own examples or work each one by hand. Never copy what the code under test returns. The one exception is a parity test for an extract-only move, a `CONSOLIDATE`, or a `REPLACE AND REPOINT`: it may take its expected values from the unmodified code on `main`; say so in the PR description.

## 2. Working Beside Other Changes & Seam Discipline

### Working Beside Open PRs
* Inspect open PRs twice (at start and before opening your PR) for overlapping **types, registrations, DB functions, and reserved migration numbers**.
* If an open PR modifies a symbol you must edit, branch from it, open your PR as a **Draft**, and place `Depends on #<PR>` at the top. If two open PRs hold symbols you must edit, stop and report.
* Put new tests in new files. Commit unrelated bugs discovered along the way under `Defects found` (or as a skipped repro test naming the defect)—never fix them in an unrelated PR and never assert broken behavior.
* Skipped tests are not passed tests; report every suite run and skipped.

### Seam & Interface Rules
* **No 1:1 ceremony interfaces on pure logic:** Create interfaces only for I/O boundaries, volatile external dependencies, or genuine polymorphic variation. Keep pure deterministic logic in `static` methods or delegates.
* **No infrastructure leakage across seams (Mandatory):** Never expose `IQueryable<T>`, `DbDataReader`, `HttpResponseMessage`, or mutable ORM entities on domain seam signatures. Seams speak domain types and explicit result contracts.
* **No Default Interface Methods (DIMs) on seams (Mandatory):** DIMs silently bypass decorators. Evolve seams additively via a new narrow role interface.
* **Decorators are for cross-cutting plumbing only:** Use decorators for logging, auditing, retries, or caching—not to sneak domain rules around core logic. Escalate to `CHANGE` or `CONSOLIDATE` if more than **2 decorators** would stack on one interface.
* **Verify DI composition:** Register each new implementation of a seam in every composition root (Section 0), or say in the PR description why one is left alone (Section 5). Any wiring or decorator change requires a composition test asserting resolved types, **actual decorator execution order**, and typed `AddHttpClient` resolution.
* **One algorithm, one home (Mandatory):** New code calls the shipped logic it needs. Never repeat a shipped loop, validation rule, or multi-step calculation, verbatim or with a variation. The only exception is a single arithmetic expression (for example `principal * rate * yearFraction`); a validation rule is never exempt, however short. If the shipped logic cannot be called as it stands, it needs an extract-only move (next rule). Logic that is new has one home too: when two changes in flight both need it, one PR writes it and the other waits for it (`Depends on #<PR>`); nobody fakes or copies it meanwhile.
* **Extract-only moves:** When new code needs a shipped calculation that cannot be called as it stands, you may move it into one shared function. Only what the new callers must supply becomes a parameter or delegate; control flow, boundaries, validation, ordering, and rounding move verbatim. Delete the original and repoint the shipped caller: leaving it beside a parameterized copy is a copy, not a move. Every existing caller gets identical results and every existing test passes unmodified. The move edits a shipped type, so before you make it you need a `CHANGE` or `CONSOLIDATE` ticket naming that type, or the owner's approval of this move; without one, stop with `The seam is missing.` List each move under `Extract-only moves` in the PR description.
* **Missing seam:** If a ticket adds behavior, no seam fits, the edit is not additive (Section 1), and the ticket is not a `CHANGE` naming that type, stop with no edits to shipped code and report `The seam is missing.` to the owner. Propose splitting pure logic into static functions plus extracting one narrow role interface at the I/O edge—never propose mirroring a god class into an `ILegacyManager`.
* **Deliver what was approved:** If the owner approved a specific design in answer to `The seam is missing.`, build that design. That approval makes the ticket a `CHANGE` for the shipped types the approved design names. List every difference from it under `Deviations from approved design` in the PR description, with the reason. Go back to the owner before writing further code if a difference edits a shipped type the owner did not approve, adds or drops a public type, changes an approved signature, or moves approved shared logic.
* **Blocked by a contract you were given (`CONTRACT_BLOCKED`):** If a type, signature, or acceptance test that someone else fixed for this ticket (supplied with the ticket, by the owner or a reviewer, or on an open PR you depend on), or an acceptance or contract test already on `main`, makes a clean implementation impossible (e.g., missing `CancellationToken`, missing input field, contradictory test, a shared routine on another open PR that does not fit), **stop immediately** with zero workarounds and report `CONTRACT_BLOCKED:` to whoever supplied it (the owner, for a test on `main`), naming the exact symbol, the blocker, the smallest contract fix needed, and what is already on the branch. Shipped production code that does not fit is the missing-seam case above, not this one.

## 3. Defect Repair (`DEFECT` & `REPLACE AND REPOINT`)

1. **Reproduce & prove:** Write a failing test through an existing entry point (or document a manual repro) and satisfy the four defect proofs in Section 1. Never guess a fix without showing the exact failing lines and triggering input.
2. **Fix at the cause — never compensate elsewhere (Mandatory):** Edit only the defective members in the owning type. Never wrap a buggy dependency, add caller-side clamps/retries/defaults, or build a one-caller shim while leaving the shared type broken.
3. **Audit siblings across all layers:** Search other callers, copied private helpers, SQL migrations/functions, mirrored domain rules, and config defaults. Fix every true sibling in the same PR (list ruled-out copies with reasons; do not merge copies unless requested). **Remove existing caller workarounds** that would double-correct the fix.
4. **Unmasked-defect circuit breaker (Mandatory):** If an unrelated test fails because your fix stopped masking a *separate, pre-existing defect*, do not twist your fix to hide it again—stop and report both.
5. **Database defects (Mandatory):** Never edit shipped migrations. Add a new migration numbered above `main` and all open PRs, copying redefined functions from their highest-numbered prior migration. Update all C# callers/readers if signatures or nullability change, and state whether wrong rows may already exist.
6. **`REPLACE AND REPOINT`:** Use only when the entire approach of a seam-backed type is broken. Audit concrete-type leakage (`is`, `typeof`, reflection, serialization), implement the replacement in a new file, repoint all registrations/links/tests under the **same name/key**, prove full behavioral parity, and **delete the old type in the same PR** (never leave `[Obsolete]` classes behind).

## 4. Functional C# First: Mandatory Invariants vs. Engineering Preferences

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

## 5. Required PR Checklist

* **Ticket type:** `DEFECT`, `EXTEND`, `CHANGE`, or `CONSOLIDATE` (plus `Depends on #<PR>` if branched from an open PR).
* **Tests:** Exact commands/scripts run and any skipped tests; how the expected values of new tests were produced.
* **Defects found & cross-PR impact:** Unrelated bugs/warnings noticed and any open PRs impacted by signature, type, or migration changes (or `none`).
* **If `DEFECT`:** Four defect proofs (observed, authoritative intended behavior, repro, minimal scope); siblings fixed + copies ruled out; caller double-corrections removed; updated surface callers; regression assertions changed (`old -> new`); DB functions redefined + source migration + wrong-row assessment.
* **Docs:** Documents updated, or `none affected`.
* **If `EXTEND`:** Additive edits to shipped types (each edit, or `none`).
* **If wiring changed (any ticket type):** Registrations changed vs. left alone (with reasons); linked `.csproj` entries; composition execution-order test confirmation.
* **If `REPLACE AND REPOINT`:** Why in-place repair was insufficient; all repointed sites; confirmation that existing tests pass and old type is deleted.
* **If `CHANGE` / `CONSOLIDATE`:** One-sentence justification (missing seam or consolidation scope) and modified assertions.
* **If the PR moves shipped logic or follows an owner-approved design:** `Extract-only moves` (each move); `Deviations from approved design` (each difference, or `none`).
* **If blocked:** `The seam is missing.` (no edits to shipped code; state what is already on the branch), or `CONTRACT_BLOCKED:` with exact symbol, blocker, and minimal change needed (no workaround edits; state what is already on the branch).
