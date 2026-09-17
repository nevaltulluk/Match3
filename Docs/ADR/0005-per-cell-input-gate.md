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

`MaxActiveChains` is the switch between single-chain and concurrent play. At 1 it reproduces the
classic state machine exactly - one cascade in flight means every cell is refused, because the
`activeChains < MaxActiveChains` clause short-circuits before the per-cell checks are reached. The
game ships at 2, so a settled pair can be swapped while an earlier cascade is still falling. The
soak test `RaisingTheChainCapKeepsTheBoardAndTheViewInAgreement` covers the overlap path.

Raising the cap was not free on the controller side. `Match3Game` had a `State.Reverting` that the
rejection shake owned, and leaving it always went to `Idle` - so a non-matching swap made during a
cascade dropped the controller out of `Draining` and `OnDrained` never ran, losing the settle
payout, `BoardSettled`, and the deadlock check. The shake is presentation with no board state
behind it, and input is accepted throughout it, so the state was removed rather than repaired:
`Reject` now fires the tween and leaves the board's phase alone. The general rule this came from
is that the controller's state should describe what the *board* is doing, never what one gesture's
animation is doing.

Because the gate is per cell, input buffering only has to hold a gesture for the cells it
refused, not for the whole board.
