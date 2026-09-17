# Plan 1 of 4 - Core Logic, Config and Events

**Goal:** a fully unit-tested match-3 rules engine with zero Unity dependencies, plus the config and event plumbing the later phases hang off. Nothing is visible on screen at the end of this phase - correctness is proven by tests.

**Depends on:** nothing.
**Unblocks:** Plan 2 (Playable Board).

---

## Guiding principle

The core decides *what happens*; the Unity layer only animates what the core already decided. `SwapResolver` mutates the board to its final state and returns an ordered list of `ResolveStep` objects. This keeps match detection, collapse, scoring, power-ups and deadlock handling testable in EditMode without opening a scene.

**The board is the animation contract, not the step list.** Because a move resolves instantly while its animation is still playing, the board always runs ahead of what is on screen. The view therefore reconciles towards the board rather than replaying steps as literal instructions: every piece carries a stable id, the board is the authoritative id-to-cell mapping, and a `ResolveStep` is *choreography* - what popped, what detonated, in what order - rather than a movement script. Plan 2 builds the view against that contract; this phase exists to make it expressible.

Two consequences land in this phase. Pieces need ids, and the deadlock reshuffle has to become the caller's decision instead of something `TrySwap` does on its own.

```mermaid
flowchart LR
    Swap["TrySwap(a, b)"] --> Valid{"adjacent and\ncreates match?"}
    Valid -->|no| Reject["SwapOutcome.Valid = false"]
    Valid -->|yes| Loop["cascade loop"]
    Loop --> Find["MatchFinder.Find"]
    Find --> Clear["clear + create specials\n+ chain TNT detonations"]
    Clear --> Collapse["CollapseResolver:\nfalls then spawns"]
    Collapse --> Score["ScoreRules.Points(...)"]
    Score --> Step["emit ResolveStep"]
    Step --> More{"new matches?"}
    More -->|yes| Find
    More -->|no| Deadlock{"resolveDeadlock?"}
    Deadlock -->|no| Done["return steps"]
    Deadlock -->|yes| Moves{"any legal move?"}
    Moves -->|no| Shuffle["ShuffleResolver -> shuffle step"]
    Moves -->|yes| Done
    Shuffle --> Done
```

---

## Scope

### 1. DOTween

Install DOTween into `Assets/Plugins/Demigiant`, run its setup utility panel, and **commit the folder** (not just install it locally) so the project opens cleanly on both Windows and Mac. Verify it resolves from asmdef-based assemblies, not only from `Assembly-CSharp`.

Nothing in this phase uses DOTween, but doing the install first means Plan 2 is never blocked on it.

### 2. `Match3.Core` assembly

New folder `Assets/Code/Match3/Core/` with its own `Match3.Core.asmdef` and no assembly references. `Assembly-CSharp` auto-references asmdef assemblies, so **no existing file needs to change** - this is the minimum-risk way to make the logic referenceable from a test assembly.

Types:

- `GridPos` (readonly struct, x/y), `PieceType { Normal, Tnt }`, `PieceColor` (byte id), `Piece` (id + color + type)
- `Board` - flat `Piece[]` with `Width`/`Height` indexer, `Swap`, `IsAdjacent`, and the piece-id allocator
- `IRandomSource` + `SeededRandom` - injected everywhere randomness is used, so every test is deterministic
- `MatchFinder.Find(board)` - scans rows and columns for runs of `MinMatch`+, merges intersecting runs into `MatchGroup { Cells, Length, IsIntersection }`
- `SwapResolver.TrySwap(board, a, b, rules, random, resolveDeadlock)` - the single entry point
- `ResolveStep` - one per cascade tier: `Cleared`, `SpecialsCreated` (cell + new piece + replaced id), `Detonations` (TNT origin + affected cells), `Falls` (from -> to), `Spawns` (cell + piece), `CascadeIndex`, `ScoreDelta`
- `CollapseResolver` - column-wise gravity producing `Falls`, then top-up `Spawns`
- `BoardFiller.CreateInitialBoard(...)` - fills with no pre-existing match and guarantees at least one legal move
- `PossibleMoveFinder.HasAnyMove(board)` and `ShuffleResolver` - deadlock detection plus reshuffle, emitted as its own step so the view can animate it
- `ScoreRules` - `points = piecesCleared * PointsPerPiece * (1 + cascadeIndex * CascadeBonus)`, plus a flat bonus for 4/5-length matches

**Power-up rule:** a match of 4+ (or an intersecting L/T) converts the swapped-into cell to `Tnt` instead of clearing it. Clearing a `Tnt` as part of a match detonates a 3x3 area, which can chain into other TNTs within the same step. TNT detonations score their cleared cells at the current cascade tier.

### 2a. Piece identity

Every `Piece` carries an `Id`. The id means **visual identity, not logical continuity**: any change to how a piece looks mints a fresh id. That rule is what lets the view answer "is the thing I am looking at the thing the board thinks is here?" with a single integer compare, which is the whole basis of Plan 2's input gate.

The allocator lives on `Board` (`board.NextPieceId()`) rather than being injected. The board owns its pieces, so it owns their id space; ids stay unique within a board, `Clone` carries the counter, and no call signature has to grow a parameter. Ids are deterministic for a given seed because they depend only on the order pieces are placed, which is already deterministic.

Where ids are minted:

| Site | Behaviour |
| --- | --- |
| `BoardFiller.FillWithoutMatches` | new id per cell |
| `BoardFiller.TryUnlock` | new id - the recolor changes appearance |
| `CollapseResolver.RefillColumn` | new id per spawned piece |
| `SwapResolver` TNT creation | **new id** - the block visibly becomes a TNT |
| `Board.Swap`, `CollapseResolver` gravity, `ShuffleResolver` | ids travel with the piece, nothing minted |
| `ShuffleResolver`'s dead-board fallback | new ids, since it replaces the board wholesale |

The TNT row is the one that matters. The special cell survives the clear and is rewritten in place, so it may never move - if it kept its old id, the view's gate would pass on a cell that still looks like a plain block to the player but is already a bomb in the data. `SpecialCreation` therefore carries both the new piece and the `ReplacedId`, so the view can morph the right instance instead of guessing from "whatever is currently at this cell", a lookup that stops being reliable once cascades overlap.

`Id` is deliberately **excluded from `Equals` and `GetHashCode`**. Match finding, run merging and refill checks all compare colour, and the tests compare pieces by value; identity is metadata that rides along.

### 2b. Deadlock is the caller's decision

`TrySwap` takes a `resolveDeadlock` flag (default `true`, which preserves single-move behaviour). When cascades from separate moves can overlap, one move's end-of-cascade board is not the final board, so the check has to run centrally once everything has settled. `ShuffleResolver.CreateStep(board, rules, random, cascadeIndex)` exposes the shuffle-and-snapshot as a standalone step for that caller.

The shuffle also takes its **own `IRandomSource`**, separate from the refill one. `ColorPicker.PickNonMatching` consumes exactly one draw per piece placed no matter how many colours it rejects, so the refill stream's position is simply "pieces placed so far" - a property worth keeping. Fisher-Yates retries would otherwise swallow anywhere from N to 50xN draws on a single deadlock and destroy it. Both sources derive from one master seed so a run stays reproducible from a single number.

### 3. Config

Extend `Assets/AddressableData/GameConfig.json` and `GameConfiguration` in `Assets/Code/Services/FileServices/IFileLoader.cs` with a clearly-named `Match3` section:

`GridWidth`, `GridHeight`, `ColorCount`, `MinMatch`, `RoundSeconds`, `PointsPerPiece`, `CascadeBonus`, `SpecialMatchLength`, `SwapSeconds`, `FallSecondsPerCell`, `PopSeconds`.

The legacy `GameButtons` / `RepeatMode` / `GameSpeed` fields stay for the Easy/Medium/Hard presets, but the shipped mode reads the new section. Keep the existing sync Addressables load in `Assets/Code/Managers/ConfigurationLoader.cs` and add a **hardcoded fallback** so a missing or invalid config can never produce a null board config.

### 4. Events

Fill in the currently empty `Assets/Code/Events.cs` with the payload types the existing `EventBus.Subscribe` / `Fire` API expects:

`GameStarted`, `TimeChanged`, `ScoreChanged`, `MatchCleared`, `SpecialCreated`, `SwapRejected`, `BoardShuffled`, `GameEnded` (score, isNewBest).

`SwapRequested` joined them in Plan 2, and Plan 3 reshapes the two round-boundary payloads once a level has a win condition: `GameStarted` carries the level objective and `GameEnded` reports whether the level was cleared instead of `isNewBest`, which the dropped high-score list would have filled.

UI and audio will subscribe to these in later phases; they never reach into gameplay classes directly. Every subscriber unsubscribes in `OnDestroy`.

**Score is one authoritative running total, not a stream of per-chain deltas.** `ScoreChanged` carries `Total` (plus `Delta` for a floating "+50" popup) and the HUD animates a single counter towards it. A counter converging on a total is idempotent and order-independent, so it does not care which chain produced a delta or in what order events arrive, and a dropped event self-corrects on the next one. That makes the score UI immune to the entire concurrency question, which is why it is worth fixing now rather than after Plan 3.

Cascade tier and position are *flavour*, and belong on the per-event payloads instead: `MatchCleared` carries `Cells`, `Cascade` and a `ChainId`. Those drive popup placement, audio pitch ladders and shake intensity, which are naturally per-event and do not accumulate. `ChainId` is what lets audio keep a clean 0-1-2 pitch ladder per chain rather than an interleaved 0-0-1-1-2 once two cascades overlap.

### 5. Tests

`Assets/Tests/EditMode/` with `Match3.Core.Tests.asmdef` referencing only `Match3.Core` plus the test framework.

Coverage:
- horizontal, vertical and L-shaped match detection
- no-match swap rejected; non-adjacent swap rejected
- cascade chains produce correctly ordered steps
- gravity and refill counts per column
- initial board has no pre-existing matches and at least one legal move
- deadlock triggers a shuffle step, and `resolveDeadlock: false` suppresses it
- score math including the cascade multiplier and 4/5-length bonuses
- TNT created on a 4-match, 3x3 detonation, and chained detonations
- piece ids are unique, survive swaps / gravity / shuffles, and are reminted on refill and on TNT creation
- `SpecialCreation.ReplacedId` names the piece the TNT replaced
- ids do not participate in `Piece` equality

---

## Files touched

- new: `Assets/Code/Match3/Core/*` + `Match3.Core.asmdef`
- new: `Docs/Match3.Core-Definitions.md` (class and function signatures; no summaries in the C# sources)
- new: `Assets/Tests/EditMode/*` + `Match3.Core.Tests.asmdef`
- new: `Assets/Plugins/Demigiant/*` (DOTween)
- edit: `Assets/Code/Events.cs`
- edit: `Assets/Code/Services/FileServices/IFileLoader.cs`
- edit: `Assets/Code/Managers/ConfigurationLoader.cs`
- edit: `Assets/AddressableData/GameConfig.json`

## Done when

- All EditMode tests pass and the core compiles with no `UnityEngine` usage.
- `ConfigurationLoader` returns a valid `Match3` config even with the JSON deleted.
- DOTween is committed and referenced without editor errors.
- Every piece on a resolved board has a unique id, and ids are reproducible from the seed.
- `TrySwap(..., resolveDeadlock: false)` never mutates the board beyond its own cascade.

---

## To-do list

- [ ] Install DOTween into `Assets/Plugins/Demigiant`, run its setup panel, commit the folder, and verify it resolves from asmdef assemblies
- [x] Create `Match3.Core.asmdef` and the value types: `GridPos`, `Piece`, `PieceType`, `PieceColor`, `Board`
- [x] Implement `IRandomSource` / `SeededRandom` for deterministic logic
- [x] Implement `MatchFinder` with run scanning and intersection merging
- [x] Implement `CollapseResolver` (column gravity -> falls, then top-up spawns)
- [x] Implement `ResolveStep` / `SwapOutcome` and `SwapResolver.TrySwap` cascade loop
- [x] Implement `BoardFiller.CreateInitialBoard` with no-match and has-move guarantees
- [x] Implement `PossibleMoveFinder` and `ShuffleResolver` for deadlock handling
- [x] Implement `ScoreRules` (per-piece points, cascade multiplier, 4/5-length bonus)
- [x] Implement TNT power-ups: creation on 4+/intersection, 3x3 detonation, chaining
- [x] Extend `GameConfig.json` and `GameConfiguration` with the `Match3` section
- [x] Add a hardcoded config fallback to `ConfigurationLoader`
- [x] Define all event payload types in `Events.cs`
- [x] Create `Assets/Tests/EditMode` with `Match3.Core.Tests.asmdef`
- [x] Write tests: match detection (horizontal, vertical, L-shaped)
- [x] Write tests: swap validation (non-adjacent, no-match rejection)
- [x] Write tests: cascade ordering, gravity and refill counts
- [x] Write tests: initial board guarantees and deadlock shuffle
- [x] Write tests: score math and TNT creation / detonation / chaining
- [x] Add `Piece.Id` and the `Board.NextPieceId()` allocator; keep the id out of equality and drop the id-preserving `AsType`
- [x] Mint ids at every construction site: initial fill, `TryUnlock` recolor, refill spawns, TNT creation, shuffle fallback
- [x] Carry `ReplacedId` on `SpecialCreation` so the view can morph rather than pop-and-spawn
- [x] Add the `resolveDeadlock` flag to `TrySwap` and expose `ShuffleResolver.CreateStep` for the central check
- [x] Give the shuffle its own `IRandomSource`, derived from the same master seed as the refill source
- [x] Reshape `ScoreChanged` to an authoritative total, and move cascade tier plus `ChainId` onto `MatchCleared`
- [x] Write tests: id uniqueness, id persistence through swap / gravity / shuffle, remint on refill and TNT, `ReplacedId`, equality ignoring id
- [x] Write tests: `resolveDeadlock: false` leaves a dead board unshuffled
