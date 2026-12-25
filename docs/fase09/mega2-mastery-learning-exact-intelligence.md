# MEGA2 — Exact fourth-root comparisons for mastery repricing

Checkpoint: MasteryLearningRepricing, 2483 tests / 379 paths. This is a pure mathematical refinement of the already-approved `sqrt[4](INT base / 10)` factor. It does not change the formula, aptitude scale, rank factors, talent composition, transfer rate, input units, or progression policy.

## Exact comparison

Let `q = fourthRoot(r)`, where `r = INT base / 10` is an exact nonnegative rational, and let `a` and `b` be nonnegative rationals. Then:

`a * q >= b` exactly when `a^4 * r >= b^4`.

`MasteryLearningRepricing` now uses this identity with `BigInteger` rational arithmetic. It does not approximate `q` to determine rank crossings, remaining base, final progress, or cent rounding. The approved rank, aptitude, transfer and talent factors remain decimal inputs represented as exact rationals. MT05 is still re-evaluated at each rank.

The existing `MasteryLearningApprovedMath.Factors` API still exposes its diagnostic decimal approximation for compatibility; repricing uses its validated rank/aptitude factors and deliberately does not consume its approximate `IntelligenceFactor` value.

## Midpoint policy is unchanged

The nearest-cent rule remains applied once, after all rank transitions. An exact midpoint still returns `mastery_learning_rounding_midpoint_unresolved`. No half-up, half-even, away-from-zero, or other tie rule is selected.

The exact comparator can now distinguish values arbitrarily close to a midpoint without confusing a floating-point approximation with an exact tie. Five regressions cover values immediately below and above an irrational-root midpoint, an exact rational-root midpoint, a near-exact MAX crossing with unused base, and raw/direct equivalence under a non-perfect fourth root.

## Scope and non-goals

- Pure synthetic repricing only; no campaign executor or grant calls.
- No graph discovery or inference; supplied relation context remains synthetic and must be explicit.
- No XP legacy conversion, persistence change, or new stored precision.
- No MT promotion, sampler, acquisition, or operational authority.
- No change to MAX, point purchases, natural point balance, or N7–N10.
- No PostgreSQL regression is added because the slice is algebraic and has no persistence behavior.

The package is a DEV candidate. The container has no .NET SDK, so compilation, format verification, xUnit, and integrated DEV results must come from the approved background Windows run. The installer and PostgreSQL probe are carried forward byte-for-byte from the Repricing package. Keep the database PowerShell running, API/Vite off, remove `PWDEBUG`, run in the existing noninteractive background shell, and stop at the first result. Playwright remains headless by the baseline configuration.
