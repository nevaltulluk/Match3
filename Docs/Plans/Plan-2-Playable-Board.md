# Plan 2 of 4 - Playable Board

**Goal:** turn the tested rules engine into something you can actually play in `GameScene` - pieces on screen, both input methods working, cascades resolving, timer counting down. Feel is functional, not yet juicy; that is Plan 4.

**Depends on:** Plan 1 (Core Logic, Config and Events).
**Unblocks:** Plan 3 (Game Loop and UI), Plan 4 (Feel, Audio and Polish).

**Status:** implemented. The board plays; the two open items at the bottom are a verification pass and the concurrency measurement, neither of which blocks Plan 3.

---

## Architecture

`Match3Game` is the only class that mutates game state. A move resolves in the core **instantly**, so the board is always ahead of what is on screen and the view's job is to converge on it, not to replay it.

Three layers, split on *decision vs. execution* rather than core vs. Unity:

```mermaid
flowchart TB
    Core["Match3.Core (pure)\nBoard, SwapResolver, ResolveStep"]
    Sim["Match3.Sim (pure, no UnityEngine)\nchains, piece targets, arrival flags,\ninput gate, backlog, idle detection\ndriven by an injected clock"]
    View["Match3.Runtime (Unity)\nBoardView, PieceView, PiecePool,\nBoardAnimator, BoardInput"]
    Core --> Sim --> View
    View -. "pointer events, tween completion" .-> Sim
```

`Match3.Sim` is the new piece and the reason for the split. It holds every decision that depends on *timing* - which pieces have arrived, whether an input is legal right now, how far behind the view is - with no `UnityEngine` reference and an injected clock. The Unity layer reads it and drives tweens; it decides nothing.

That boundary is not architectural purity for its own sake. If input legality depends on animation progress, then the set of reachable game states depends on time, and a headless solver that only drives `Match3.Core` would be measuring a different game than the one players get. Keeping the timing model pure means the solver runs the real thing at whatever step size it likes, and the interesting behaviours become EditMode-testable instead of trapped in a `MonoBehaviour`.

### Ship it single-chain first

The reconciler is a structural choice; concurrent input is a feature flag on top of it. Retrofitting a step-replaying `BoardView` into a reconciler later is a rewrite, whereas letting a reconciler run more than one chain is a cap change. So build the reconciler now, ship this phase with `MaxActiveChains = 1` and the classic `Idle` gate, and flip concurrency on once the board plays cleanly.

```mermaid
stateDiagram-v2
    [*] --> Intro
    Intro --> Idle : board entrance
    Idle --> Swapping : SwapRequested (gate passes)
    Swapping --> Reverting : no match
    Reverting --> Idle
    Swapping --> Draining : match found
    Draining --> Draining : chains reconciling
    Draining --> Idle : all chains drained
    Idle --> Shuffling : drained and no moves left
    Shuffling --> Idle
    Idle --> GameOver : timer expired
    GameOver --> [*]
```

With `MaxActiveChains = 1`, `Draining` accepts no input and this is exactly the old state machine. Raising the cap is the only change concurrency needs.

---

## Scope

### 1. Piece prefabs and visuals

Author our own **SpriteRenderer** piece prefabs from `Assets/RSGFreebies/Textures/Blocks/*.png` (blue, green, red, yellow, plus TNT for the power-up).

The shipped mesh prefabs in `Assets/RSGFreebies/Prefabs/Blocks/` are deliberately **not** used. They are `MeshRenderer` quads on Unity's built-in Quad mesh, rotated flat for a top-down camera and drawn with unlit URP materials. They do render correctly under this project's 2D Renderer, but a `SpriteRenderer` gives Inspector-editable sorting layers, direct `color` tweening for the Plan 4 pop and flash effects, and Sprite Atlas batching, none of which need per-instance `MaterialPropertyBlock` work. Since the board uses grid-based logic rather than colliders, nothing else is lost. Their particle and FX prefabs are still reused in Plan 4.

The five block textures are imported as **Sprite (Single)** with pixels-per-unit set to each texture's own width - 446 for `block_blue` / `block_green` / `block_red`, 512 for `block_tnt`, 256 for `block_yellow` - so every piece measures exactly one world unit despite the inconsistent source resolutions.

`PieceVisualCatalog` (ScriptableObject) maps `PieceColor` / `PieceType` to sprites. This is a deliberate split from the existing JSON config: **JSON holds numeric tunables, ScriptableObjects hold asset references**, because JSON cannot reference sprites and `JsonUtility` cannot round-trip them.

### 2. `Assets/Code/Match3/Sim/` - the pure decision layer

Its own `Match3.Sim.asmdef` referencing only `Match3.Core`. No `UnityEngine`, driven by `Tick(float deltaTime)` from an injected clock.

- `ResolveChain` - one accepted move: its ordered `ResolveStep`s, which tier is currently playing, and how much of that tier is done.
- `PieceTracker` - the id-to-cell map the view reconciles against, plus an **arrived** flag per piece. A piece is arrived when its view position matches its board cell and nothing is tweening it.
- `InputGate` - answers "may the player swap these two cells right now?" (below).
- `Backlog` - pending tier count, and the playback speed multiplier derived from it.
- `MatchSim` - the orchestrator the Unity layer actually talks to: owns the active chains, applies each tier to `PieceTracker`, and exposes `Deltas` / `Tiers` / `IsIdle` / `MaxActiveChains` / `AgreesWith`. It emerged during implementation because the view needs one surface to read, not four.
- `SimTimings`, `PieceDelta`, `TierPresented` - the durations the sim plays tiers at, the one-piece retarget the view consumes, and the tier-was-presented record the game publishes score from.
- `ISimClock` - so the solver can run fixed-step or instant. No concrete `SimClock` was needed: Unity calls `Tick(float deltaTime)` with `Time.deltaTime` and the tests inject a `FixedStepClock` harness.

**The input gate.** A swap is legal when both tapped cells hold a piece whose id matches `board[cell].Id`. That single compare is sufficient, and it is strictly stronger than asking "is this piece moving?" - because motion is the wrong predicate. Three desyncs involve no motion at all: a cell mid-pop still shows a piece the board has already replaced by gravity; a refill spawn is in the board while its sprite is still above the mask; and a freshly created TNT never moves but changes appearance in place. The id test catches all three, and it also covers the player's own swap, which `TrySwap` applies to the board without recording it in any step.

The gate is self-maintaining: as pieces arrive, more of the board becomes legal, with no in-flight set to compute or shrink. Pieces at the bottom of a column settle first, so the bottom of the board is playable soonest.

**Accepting a move mid-cascade.** `Match3Game` calls `TrySwap` on the real board - no clone and no speculation, because the gate has already established the move is legitimate from the player's point of view, and a rejected swap reverts itself while consuming zero random draws. The new chain starts its own cascade at index 0 with its own TNT placement, which is correct because the core resolves strictly serially no matter how the animations overlap. A patient player and an impatient one making the same moves produce the *identical* sequence of core operations; only the presentation differs.

### 3. `Assets/Code/Match3/Runtime/` - the Unity layer

- `Match3Game : MonoBehaviour` - owns the `Board` and the sim, runs the state machine above, calls `SwapResolver` with `resolveDeadlock: false`, and publishes events through the existing `EventBus`.
- `GameSession` - countdown timer from `RoundSeconds`, `Running` / `Ended` state, and **two** score totals: `Resolved` (core truth, immediate) and `Displayed` (advanced on animation). `GameEnded` reads `Resolved`, so nothing is lost to a cascade that was still draining when the round ended. Plan 3 puts the level objective behind the same total.
- `BoardView` - **a reconciler, not a replayer.** Holds `PieceView`s keyed by piece id, treats the board as the authoritative id-to-cell target, and whenever a piece's target changes it kills the running tween and restarts it from the piece's current world position. Falls are *derived* from the target diff rather than read as instructions, which is what makes a mid-cascade move able to retarget pieces that are already falling.
- `PieceView` - `SpriteRenderer`, sorting order, and the tween handles for its own move / pop / spawn.
- `PiecePool` - generic pooled spawner so nothing is instantiated during play. A piece returns to the pool only **after** its tweens are killed, and a recycled view never resurrects with a stale handle - under constant retargeting this is the most likely source of "a piece froze in the wrong place" bugs.
- `BoardAnimator` - the **single** place DOTween is used, exposing intent-named methods (`Swap`, `RejectShake`, `Fall`, `Pop`, `Spawn`, `MorphToSpecial`) with durations from the `Match3` config section. Owns every tween handle. This phase implements them functionally; Plan 4 tunes them for feel.
- `BoardFeel` - the serialized cosmetic tuning `BoardAnimator` reads (eases, punch scales, `PopFxProfile`), deliberately holding nothing that gameplay timing depends on. Anything the sim must agree with stays in `SimTimings`, so a designer dragging a slider cannot desync the board from the view.
- `PopFxPool` - pooled particle bursts on clear, so the pop reads as something happening rather than a sprite disappearing. Plan 4 takes this further with the RSGFreebies prefabs.

`ResolveStep` is choreography here, not a movement script: it says what popped, what detonated, in what order and with what stagger. Because `CollapseResolver` only ever moves pieces within a column, every `Fall` satisfies `From.X == To.X`, so the view groups falls by column and animates all columns simultaneously.

TNT creation animates as a **morph** using `SpecialCreation.ReplacedId`, not a pop followed by a spawn.

### 4. Draining, deadlock and score

**Idle is a state predicate, not a callback.** The system is idle when every piece's view position equals its board cell and no tween is active. Chaining `OnComplete` callbacks would be fragile here, because retargeting kills tweens constantly and an interrupted tween can swallow or prematurely fire the signal. The same predicate doubles as an editor-only assertion that the view and board agree whenever everything settles, which catches every desync class cheaply.

**Deadlock runs on drain.** Once idle, `Match3Game` checks `PossibleMoveFinder.HasAnyMove` and, if dead, plays `ShuffleResolver.CreateStep`. This is a correctness requirement rather than a polish choice: with overlapping chains, one move's end-of-cascade board is not the final board. Note that a dead final board means no further move can be accepted anyway, so nothing can slip in during the drain - but suppress the reject shake once the core knows the settled board is dead, or the player collects rejection feedback on a board with no moves.

**Backlog speeds the drain up, it never drops work.** The multiplier is continuous and eased (a step function reads as stutter), capped around 2x past which pieces effectively teleport, and applied per tween through `BoardAnimator` - never via global `DOTween.timeScale`, which would drag the HUD along with it. A hard cap on active chains stays as a backstop that should never fire.

**Score is one number.** The HUD converges on `GameSession.Displayed` exponentially (`Mathf.Lerp(shown, target, 1 - Mathf.Exp(-k * dt))`) so it is frame-rate independent and catches up regardless of how fast deltas arrive - a fixed points-per-second counter visibly lags once the backlog ramp kicks in, and restarting a DOTween per change stutters. At timer expiry the remaining chains drain and the counter climbs into the result popup rather than snapping.

### 5. Input

`BoardInput` using the new Input System `Pointer` (the project already has `Assets/Settings/InputSystem_Actions.inputactions` and `activeInputHandler: 1`).

Taps resolve **cell-first** - pointer to grid coords to `board[cell]`, then confirm the `PieceView` registered at that cell carries a matching id. Sprite hit-testing is wrong here, because a falling sprite sits between cells and gives an answer the gate cannot validate.

Supports both required methods:
- **tap-tap** - tap a piece to select, tap an adjacent piece to swap. The selection is keyed by **piece id, not cell**, and re-validated on the second tap: another chain's gravity can pull the selected piece down a row in between, and a cell-keyed selection would swap whatever landed there instead.
- **drag** - press, pass a distance threshold, resolve direction to a neighbour. A held piece passes the gate (it is at its final cell, merely displaced by the finger), but gravity from another chain can claim it mid-drag. **Rule: let it fire** - the piece snaps down to its new cell and the drag continues from there.

The dragged piece follows the pointer slightly before snapping. Input emits `SwapRequested(from, to)`, and a shuffle clears any pending selection.

### 6. Scene wiring

`Assets/Code/Containers/GameContainer.cs` gets real scene-scoped registrations (`Match3Game`, `BoardView`, `GameSession`) instead of being an empty placeholder. Build `GameScene` with an orthographic camera framed on the board, a board mask so spawning pieces slide in from off-board, and a background from `Assets/RSGFreebies/Textures/Backgrounds/`.

---

## Files touched

- new: `Assets/Code/Match3/Sim/*` + `Match3.Sim.asmdef` (`ResolveChain`, `PieceTracker`, `InputGate`, `Backlog`, `MatchSim`, `SimTimings`, `PieceDelta`, `TierPresented`, `ISimClock`)
- new: `Assets/Code/Match3/Runtime/Match3Game.cs`, `GameSession.cs`, `BoardView.cs`, `PieceView.cs`, `PiecePool.cs`, `BoardInput.cs`, `BoardAnimator.cs`, `BoardFeel.cs`, `PopFxPool.cs`
- new: `Assets/Code/Match3/Runtime/Catalogs/PieceVisualCatalog.cs` + its asset
- new: piece and tile prefabs under `Assets/Prefabs/Pieces/`
- new: `Assets/Tests/EditMode/Sim/*` (gate, retargeting, backlog ramp, idle detection, soak)
- edit: `Assets/Code/Containers/GameContainer.cs`
- edit: `Assets/Scenes/GameScene.unity`

## Done when

- `GameScene` plays start to finish: swap, match, clear, collapse, refill, cascade, timer expiry.
- Both tap-tap and drag input work; invalid swaps revert.
- No `Instantiate` calls during play (pool only); no errors or warnings in the console.
- `Match3.Sim` compiles with no `UnityEngine` usage and its tests run headless.
- The view/board agreement assertion holds every time the board drains.
- Raising `MaxActiveChains` above 1 needs no structural change, only the reconcile fallback. Measured in `SimSoakTests`: once two chains overlap, the older one's remaining tiers describe a board that no longer exists, so a move accepted mid-cascade must also `Reconcile` against the board or the gate progressively locks the player out. The cap alone is not quite sufficient.

---

## To-do list

- [x] Import `RSGFreebies/Textures/Blocks` as Sprite (Single) with per-texture pixels-per-unit
- [x] Author sprite piece prefabs (4 colors + TNT) in `Assets/Prefabs/Pieces/`
- [x] Create `PieceVisualCatalog` ScriptableObject and its asset instance
- [x] Create `Match3.Sim.asmdef` with `ISimClock`, `ResolveChain`, `PieceTracker` (id to cell plus arrived flags)
- [x] Implement `InputGate`: a swap is legal when both cells' view piece ids match `board[cell].Id`
- [x] Implement `Backlog` with the eased, capped speed multiplier and the `MaxActiveChains` backstop
- [x] Implement `MatchSim` as the one surface the view reads: chains in, `Deltas` / `Tiers` / `IsIdle` out
- [x] Implement `PieceView` (sprite, sorting order, tween handles)
- [x] Implement generic `PiecePool`, returning to the pool only after tweens are killed
- [x] Implement `BoardView` as a reconciler: id-keyed registry, board as target, retarget on change
- [x] Derive falls from the target diff and group them by column so columns animate in parallel
- [x] Animate TNT creation as a morph via `SpecialCreation.ReplacedId`
- [x] Implement `BoardAnimator` with functional DOTween swap / reject / fall / pop / spawn / morph, owning every handle, scoping the speed multiplier per tween
- [x] Split cosmetic tuning into `BoardFeel` so nothing the sim agrees with is designer-editable
- [x] Implement `GameSession` with separate `Resolved` and `Displayed` totals
- [x] Implement `Match3Game` state machine, calling `TrySwap` with `resolveDeadlock: false`
- [x] Implement the idle predicate (all pieces at target, no tweens) and the editor-only view/board assertion
- [x] Run the deadlock check on drain via `ShuffleResolver.CreateStep`, suppressing reject feedback on a dead board
- [x] Publish gameplay events through `EventBus` (the HUD that consumes them is Plan 3)
- [x] Implement `BoardInput` with cell-first resolution and id-keyed, re-validated tap-tap selection
- [x] Add drag-to-swap with threshold, pointer follow and snap; held pieces snap down when gravity claims them
- [x] Ship with `MaxActiveChains = 1` so this phase behaves exactly like the old `Idle` gate
- [x] Register `Match3Game`, `BoardView` and `GameSession` in `GameContainer`
- [x] Set up `GameScene`: orthographic camera framing, board mask, background
- [x] Add pooled `PopFxPool` bursts on clear so a pop reads as an event rather than a disappearance
- [ ] Verify a full round plays cleanly with no console errors and no runtime instantiation
- [ ] Instrument how often and how long input is blocked, then decide whether to raise `MaxActiveChains`
