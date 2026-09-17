# ADR 0002 - Arrival is polled, not chained off tween callbacks

**Status:** accepted

## Context

The obvious way to sequence a cascade is to chain it: pop, then in the completion callback start
gravity, then in *its* callback check for new matches. It works until something interrupts the
chain - a shuffle mid-cascade, a level ending on the clock, the player quitting to the menu - at
which point a half-run callback chain is holding state nobody can inspect.

It also makes "is the board idle?" unanswerable except by asking whether a particular callback
has fired yet, which is not a question a headless test can ask.

## Decision

Nothing in `Match3.Sim` subscribes to a tween. The view calls `PieceTracker.MarkArrived(id)` when
a piece's tween completes, and that is the only inbound signal. `MatchSim.IsIdle` is a predicate
over state:

```csharp
public bool IsIdle => _chains.Count == 0 && Pieces.AllArrived;
```

`ResolveChain` advances by being ticked with a delta, not by being called back.

## Consequences

Any state is inspectable at any frame, and interrupting playback is just dropping the chain - no
callback is left holding anything.

A headless test can step the whole model with `MarkAllArrived()` and a synthetic delta, which is
what makes the soak tests possible.

The cost is a per-frame poll instead of an event, which for a board of this size is nothing.
