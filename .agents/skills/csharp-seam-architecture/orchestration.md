# Optional: Dividing One Ticket Among Agents

This note is not part of the skill's rules. `SKILL.md` governs how software is constructed and applies unchanged to every participant. Whether one agent or several do the work is decided by whoever orchestrates it. One agent per ticket is the baseline.

## The division described here

* A **contract author** writes the data definitions, the signatures (each with a one-line purpose statement and a body that only throws `NotImplementedException`), the DI registrations for them with their composition test, and worked input-output examples as failing tests. That work is committed before anyone writes logic. Logic authors branch from the contract PR (`Depends on #<PR>`); it is not merged to `main` on its own.
* One or more **logic authors** then fill in the bodies and update the documents, at the same time, each in files nobody else edits.

## When it may be worth considering

* Two or more agents working at the same time must edit or newly write the same calculation, the same type's members, or the same file. Both merely calling the same shipped code does not count.
* A new I/O, external, or polymorphic boundary that two or more agents will implement or consume at the same time.

A change touching several files, a `DEFECT`, or a ticket whose only shipped-code edits are additive is not a reason.

## If you choose it

* **A write set is the files one logic author alone may edit, and it is whole files.** Give each logic author's stubs a file no other author edits. A write set may be narrower than a file only when the new code needs the private state of a shipped type; then name each member and make each stub a single `throw` line.
* **Never make write sets disjoint by copying.** `SKILL.md` Section 2 (one algorithm, one home) still applies: shared shipped logic is called or moved by an extract-only move, and shared new logic goes to one author with the others sequenced after it.
* **A hand-off note** (the contract PR's description, or one committed file where there are no PRs) holds a `WRITE_SETS` table: each author's implementation files, new unit test file, and the documents that author updates. It also carries what the PR checklist asks for: how expected values were produced, extract-only moves, deviations from an approved design.
* **The contract is read-only to logic authors:** data definitions, signatures, DI wiring, the worked examples, and the note. A logic author who cannot build cleanly against it returns `CONTRACT_BLOCKED:` (`SKILL.md` Section 2).
* **The contract author** names each logic author's unit test file but does not create it, and never asks for an edit outside the write set it assigned.
* **Hard enforcement sits outside the agents:** check each logic author's diff against its write set in CI or the orchestrator.

```markdown
### WRITE_SETS
| Author | Implementation File(s) and Documents | New Unit Test File | Read-Only Dependencies |
|---|---|---|---|
| Agent A (Core) | `src/Core/RolloverCalculator.cs`, `README.md` | `tests/Unit/RolloverCalculatorTests.cs` | `Contracts/RolloverContracts.cs`, `Contracts/IRolloverCalculator.cs` |
| Agent B (Store) | `src/Infra/PostgresRolloverStore.cs` | `tests/Integration/PostgresRolloverStoreTests.cs` | `Contracts/IRolloverStore.cs`, `db/migrations/042_rollover.sql` |

- Expected values in `AcceptanceTests/RolloverContractTests.cs`: each example worked by hand.
- Extract-only moves: none. Deviations from approved design: none.
```

## What it has cost so far

One exploratory experiment (December 2026, five small tickets on a small library). Each figure is a single observation.

* Running every ticket through this division cost about 2.5x a single agent with one model throughout, and over 5x with a stronger model as contract author, for the same correctness.
* The single agent made no mistakes, so the experiment could not show whether the division prevents regressions.
* The one visible benefit was a conflict-free merge of two parallel changes to shared logic. The single agent plus a merge fix was still cheaper.
* For that pair of tickets the contract step alone took the stronger model eight to ten minutes and about $2.50 to $2.80, whether or not it was allowed to try an implementation. Most of that went on deciding the design and working out the examples.

It has not been shown to be consistently cheaper or to produce better software.
