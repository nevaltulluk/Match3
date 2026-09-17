# ADR 0001 - Core and Sim are engine-free assemblies

**Status:** accepted

## Context

Match-3 rules are cheap to get right and expensive to verify through the editor. Running a
thousand randomised games to prove the board never deadlocks is a two-second job in plain C# and
a multi-minute PlayMode job if the rules are entangled with `MonoBehaviour`.

The same is true of timing. How long the board waits before it will accept the next input is a
gameplay fact, not a cosmetic one, and testing it through real tweens means testing it in real
time.

## Decision

`Match3.Core` and `Match3.Sim` are separate assemblies with `"noEngineReferences": true`.

`Match3.Core` holds the rules: the board, matching, cascades, gravity, specials, scoring,
objectives, shuffles. `Match3.Sim` holds the timing and choreography model: which tier is on
screen, where each piece currently rests, whether a cell is legal to touch.

The Unity layer depends on both. Neither depends on the Unity layer.

## Consequences

The separation is enforced at build time, not by convention - referencing `UnityEngine` from
either assembly fails to compile.

The soak tests in `Match3.Sim.Tests` drive thousands of moves through the real timing model and
assert the view never disagrees with the board, which is the single most valuable test in the
project and would not be practical otherwise.

The cost is that the sim cannot use `Vector2`, `Mathf`, `Random` or `Time`. `GridPos` replaces
`Vector2Int`, `SeededRandom` replaces `Random`, and the frame delta is passed in rather than
read. This is a small, one-time price.
