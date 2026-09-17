# ADR 0005 - Input legality is per cell, not per board

**Status:** accepted

## Context

The usual match-3 input rule is a global one: if the board is animating, refuse everything. It is
simple and it is wrong in both directions.

It is too strict, because the bottom row settles long before the top row does and stays
untouchable anyway. It is also too lax, because "nothing is animating" misses several motionless
desyncs - a cell mid-pop that gravity has already refilled, a spawn that has not started moving
yet, a piece that just morphed into a TNT and is a different piece in the same place.

## Decision

`InputGate` asks one question per cell: does the piece the view is showing here still match the
piece the board says is here?

```csharp
public bool IsCellStable(Board board, GridPos cell)
{
    return board.InBounds(cell)
           && !board[cell].IsEmpty
           && _tracker.TrySettledAt(cell, out int shownId)
           && board[cell].Id == shownId;
}
```

The identity compare is what makes this stronger than an is-anything-moving check. `CanSwap` adds
adjacency and a cap on how many cascades may be in flight at once.

## Consequences

The gate is self-maintaining. A cell becomes playable the moment its piece settles, with no
in-flight set to add to or shrink.

`MaxActiveChains` is the switch between single-chain and concurrent play. **The game ships at 1**,
which reproduces the classic state machine exactly: one cascade in flight means every cell is
refused, because the `activeChains < MaxActiveChains` clause short-circuits before the per-cell
checks are ever reached. Because the gate is per cell, input buffering only has to hold a gesture
for the cells it refused, not for the whole board - so a swipe made during a cascade still fires
the moment the board settles.

## Raising the cap is not a one-value change

Two things have to be done first, and the second is the expensive one.

**The controller state must describe the board, not a gesture.** `Match3Game` used to have a
`State.Reverting` owned by the rejection shake, and leaving it always went to `Idle`. At cap 1 that
was unreachable during a cascade; above 1 a non-matching swap mid-cascade would drop the controller
out of `Draining` so `OnDrained` never ran, losing the settle payout, `BoardSettled` and the
deadlock check. That state has been removed - `Reject` now fires the tween and leaves `_state`
alone - so this part is already done.

**`Reconcile` has to be wired into the controller, and it is not.** `SwapResolver.TrySwap` mutates
the board to its final state in one call and the sim replays that as tiers over time. With one
chain the replay lands exactly on the board. With two, the older chain's remaining tiers describe a
board that no longer exists, replay drifts, and `OnDrained`'s `AgreesWith` assertion fires. The
board is meant to be the tie-breaker via `MatchSim.Reconcile`, which **no Unity-layer code calls
today**.

`RaisingTheChainCapKeepsTheBoardAndTheViewInAgreement` is green because it reconciles twice - once
on every move that lands mid-cascade, and once more after the final drain before asserting. The
single-chain soak runs assert agreement straight after draining with no reconcile at all. That
contrast is the point: tier replay alone is *designed* to drift once chains overlap.

Wiring it carries a presentation question that has not been answered. Reconciling when an
overlapping move lands retargets every piece to the board's final state at once, so positions would
resolve immediately while the pops and score still play out tier by tier. Reconciling only at drain
keeps the cascade animating but leaves the gate briefly able to call a cell settled that the board
has moved past. Neither has been playtested.

