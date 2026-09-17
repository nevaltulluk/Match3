# Architecture

Three layers, separated by what each is allowed to know about.

```mermaid
flowchart TD
    subgraph core["Match3.Core - no UnityEngine"]
        Board["Board, Piece, GridPos"]
        Resolvers["SwapResolver, TierResolver\nCollapseResolver, MatchFinder\nDetonationResolver, ShuffleResolver"]
        Rules["Match3Rules, ScoreRules\nLevelObjective"]
    end

    subgraph sim["Match3.Sim - no UnityEngine"]
        MatchSim["MatchSim"]
        Tracker["PieceTracker\ntarget cell vs settled cell"]
        Gate["InputGate\nis this cell touchable"]
        Chain["ResolveChain\nwhich tier is on screen"]
        Backlog["Backlog\nplayback speed"]
    end

    subgraph unity["Unity layer"]
        Game["Match3Game\nthe only thing that mutates state"]
        View["BoardView + BoardAnimator\nDOTween lives here and nowhere else"]
        Input["BoardInput"]
        Hud["GameHud, LevelEndController"]
    end

    Input -->|SwapRequested| Game
    Game -->|"resolves instantly"| core
    Game -->|"stages for playback"| sim
    sim -->|"PieceDelta, TierPresented"| View
    View -->|"MarkArrived on tween complete"| Tracker
    Game -->|events| Hud
```

## Why the split

A move resolves in `Match3.Core` in one call: `SwapResolver` returns the whole cascade as a list
of `ResolveStep` tiers, already scored, with the board in its final state. Nothing in there knows
that a cascade takes a second and a half to watch.

`Match3.Sim` owns that second and a half. It replays the tiers one at a time, tracks where every
piece currently *is* as opposed to where it *belongs*, and answers whether a given cell is legal
to touch right now. It has no `UnityEngine` reference either, which is what lets the soak tests
drive thousands of moves through the real timing model in a couple of seconds.

The Unity layer draws the result and reports back when a tween finishes. `Match3Game` is the only
class that mutates game state; everything else either decides timing or draws.

Both engine-free assemblies enforce this with `"noEngineReferences": true` in their asmdef, so the
separation is a build error rather than a convention.

The Unity layer is split in two. `Code.Services` holds config, saves, lives, audio and the event
bus; it references `UnityEngine` but nothing above it, which keeps it unit-testable. Everything
that draws or is driven by a scene stays in `Assembly-CSharp` and is verified by playing the game.

## The two positions every piece has

`PieceTracker` keeps a piece's **target** cell (where the board says it belongs) and its
**settled** cell (where its view actually rests, absent while it is moving). Almost everything
awkward about match-3 presentation falls out of having both:

- A cell mid-pop that gravity has already refilled is motionless but not touchable.
- A spawn sliding in from off-board is not yet anywhere.
- A freshly morphed TNT is a different piece in the same cell.

`InputGate` asks one question - does the piece the view is showing at this cell still match the
board - which catches all three. It is also self-maintaining: the bottom of the board settles
first and becomes playable first, with no in-flight set to shrink.

## Arrival is polled, not chained

Nothing in the sim subscribes to a tween. The view calls `PieceTracker.MarkArrived(id)` when a
piece lands, and `MatchSim.IsIdle` is a predicate over state. Retargeting kills tweens constantly
and an interrupted one can swallow its own completion, so a callback chain would be holding state
nothing can inspect.

## Two score totals

`GameSession.Resolved` is core truth and jumps the moment `SwapResolver` returns.
`GameSession.Displayed` trails it, advancing as each tier's pops actually play. The HUD reads
`Displayed`, so the number climbs with what the player is watching; the outcome and the best score
read `Resolved`, so a cascade still draining when the limit ran out still counts.

## Timing vs feel

`SimTimings` holds the numbers gameplay depends on and lives in the sim, tuned through remote
config. `BoardFeel` holds the cosmetic ones - scales, eases, particle counts - and is a
ScriptableObject an artist can drag sliders on. The test for which home a new value belongs in is
always the same: does changing it change what the player can do, or only what they see.

## Services and events

`MainContainer` (persistent, in InitScene) registers config, saves, addressables, audio, lives,
remote config and the scene loader. `GameContainer` and `MenuContainer` are scene-scoped and hold
what only their scene needs.

`EventBus` decouples gameplay from presentation: `Match3Game` fires `MatchCleared`,
`ScoreChanged`, `BoardSettled` and friends, and the HUD, audio and level-end screens subscribe.
Because the bus outlives scenes, `GameLoader` prunes handlers belonging to destroyed objects on
each scene load rather than wiping the bus wholesale.
