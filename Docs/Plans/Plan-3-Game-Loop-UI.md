# Plan 3 of 4 - Game Loop and UI

**Goal:** close the loop - Main Menu -> Level -> won or lost -> back. Plan 2 left a board that plays cleanly and tells nobody: it publishes score and time on the `EventBus` with no subscriber, and it has no notion of winning at all. This phase adds the win condition, the HUD that shows it, and the two end popups that already exist as prefabs but are in no scene.

**Depends on:** Plan 2 (Playable Board).
**Unblocks:** Plan 4 (Feel, Audio and Polish).

---

## Flow

Scene loading already exists in `Assets/Code/GameLoader.cs`, and the level the player is on already persists in `Assets/Code/Services/FileServices/UserDataLoader.cs`. The end screens are **in-scene popups** rather than a fourth scene, which keeps the finished board visible behind them and costs no load hitch.

```mermaid
flowchart TD
    Init["InitScene: MainContainer + AppBootstrap\nloading bar only"] --> Menu
    Menu["MainScene: MainMenuView\ntitle, four level slots, Play, quit"] -->|"LoadCurrentLevel()"| Game
    Game["GameScene: board + GameHud"] -->|"target score reached"| Success
    Game -->|"time or moves ran out first"| Fail
    Success["LevelEndSuccessPopup or ...PopupB\nby remote-config variant\nscore count-up, Next Level, Menu"] -->|"progress already advanced"| Game
    Success --> Menu
    Fail["LevelEndFailPopup\nNo Time! / No Moves!, Retry, Menu"] --> Game
    Fail --> Menu
```

## Already in place

Built during Plan 2 and the level-flow work that followed, so this phase extends rather than writes it:

- `Assets/Code/Data/LevelList.cs` + `Assets/Data/LevelList.asset` - ten levels, 1-based with wrap, currently carrying only `IsHard`.
- `GameLoader.LoadCurrentLevel` / `LoadNextLevel` / `LoadGame(Difficulty)`, and `UserDataLoader.CurrentLevel` / `AdvanceLevel` persisting through `Constants.GetWritablePath`.
- `MainMenuView` wiring Play, `LevelParentView` drawing the current level and the three after it, `LevelView`, and `PlayButtonView` - the last of which is written but attached to nothing.
- `LevelEndSuccessPopupView` and `LevelEndFailPopupView`, with three prefabs under `Assets/Prefabs/LevelEnd/`: `LevelEndFailPopup`, and `LevelEndSuccessPopup` plus `LevelEndSuccessPopupB` for the A/B test. All of them take a `Show(...)` call from nobody.
- `RemoteConfigService` already fetches `game_end_popup_variant` at boot, defaults to `A`, and holds the answer stable for the session. Nothing reads it.
- TMP fonts, the `EventBus` events, and `GameSession` with its `Resolved` / `Displayed` split.

---

## Scope

### 1. The level model

A level is **limited by time or by moves** and is **cleared by reaching a target score** before that limit runs out. Two limits and one goal is the whole model; the fail popup's two headers already assume exactly this shape.

The win condition goes in `Match3.Core` as a pure struct, not in `GameSession`:

```csharp
public enum LevelLimit { Time, Moves }
public enum LevelOutcome { InProgress, Cleared, Failed }

public readonly struct LevelObjective
{
    public LevelLimit Limit { get; }
    public float Seconds { get; }
    public int Moves { get; }
    public int TargetScore { get; }

    public LevelOutcome Evaluate(int score, float secondsRemaining, int movesRemaining);
}
```

Two reasons for that placement. A win condition is a rule - the same kind of thing as `Match3Rules` and `ScoreRules`, which already live there. And `GameSession` sits in the default assembly, which no test asmdef can reference, so a rule written there is a rule that cannot be tested; `Match3.Core.Tests` already references `Match3.Core`.

`Evaluate` checks **cleared before failed**, so a cascade that lands the target on the last move or the last second is a win rather than a loss. It is only ever asked once the board has drained, so it never judges a score that is still animating.

`LevelDefinition` in `LevelList` gains the authored data:

```csharp
public struct LevelDefinition
{
    public bool IsHard;
    public LevelLimit Limit;
    public float Seconds;    // read when Limit == Time
    public int Moves;        // read when Limit == Moves
    public int TargetScore;
}
```

`LevelList` grows an `ObjectiveOf(int number)` next to the existing `IsHard` / `DifficultyOf`, and its mock data gets a plausible ramp so a freshly created asset is playable. `Match3Config.RoundSeconds` stays as the fallback for a level that leaves `Seconds` at zero, which keeps the one remote-tunable number meaningful.

Note that `LevelConfig` in `Assets/Code/Services/FileServices/IFileLoader.cs` (`GameButtons`, `PointsEachStep`, `RepeatMode`, `GameSpeed`) is vestigial template data that nothing reads. The objective supersedes it. `Difficulty` survives only as the normal/hard presentation flag the menu already uses.

### 2. `GameSession` and `Match3Game`

`GameSession` takes a `LevelObjective` instead of a bare `roundSeconds` and becomes the counters the objective is evaluated against:

- `MovesRemaining` and `ConsumeMove()`, spent by **accepted swaps only** - never by a rejected swap or by the shuffle that follows a deadlock, both of which are the game's fault rather than the player's.
- `Tick` counts down only on a timed level, and still returns true on the frame the timer runs out so the caller can drain rather than cut a cascade off.
- `LimitReached` - time expired or no moves left. `Cleared` - `Evaluate` says so.

`Match3Game` changes in four places:

- `_timeExpired` becomes `_limitReached`, set either by `_session.Tick` or by the `ConsumeMove()` that empties the counter.
- `OnSwapRequested` consumes a move after `TrySwap` returns valid, and fires `MovesChanged`.
- `TickClock` only publishes `TimeChanged` on a timed level.
- `OnDrained` decides the level **before** running the deadlock shuffle, and `Finish` reports the outcome:

```csharp
if (_limitReached || _session.Cleared)
{
    Finish();
    return;
}

if (!PossibleMoveFinder.HasAnyMove(_board, _rules.MinMatch)) { /* shuffle */ }
```

That order is a fix, not a reshuffle of equivalent lines: today the shuffle runs first, so a round that ends on a dead board plays a pointless shuffle animation over a finished level before the popup appears.

Events change shape with it. `GameStarted` carries the `LevelObjective` and the level number so the HUD configures itself from one message instead of three; `GameEnded` carries `Cleared` and the `LevelLimit` in place of the `IsNewBest` that high scores would have filled; `MovesChanged(remaining, total)` is new. `Assets/Code/Events.cs` already imports `Match3.Core`, so the objective types are usable there as they are.

### 3. HUD

New `Assets/Code/Match3/UI/Hud/`, subscribing to the bus and reaching into no gameplay class:

- `GameHud` - configures itself from `GameStarted`, then routes `ScoreChanged`, `TimeChanged`, `MovesChanged` and `MatchCleared`. It shows the timer widget or the moves widget by limit type, so one prefab serves both level kinds.
- `ScoreView` - converges on the running total exponentially, `Mathf.Lerp(shown, total, 1f - Mathf.Exp(-k * dt))`, which is frame-rate independent and catches up however fast the deltas arrive. A fixed points-per-second counter visibly lags once the backlog ramp kicks in, and restarting a DOTween per change stutters. Beside it, the goal: `score / target` and a fill normalised on the target, because a target score the player cannot see is not a goal.
- `TimerView` - `mm:ss` from `TimeChanged`.
- `MovesView` - the counter from `MovesChanged`.
- `ComboPopup` - a pooled floating `+N` at the match location, reading `MatchCleared` cells and the cascade tier. This needs cell-to-world, which `BoardView.WorldOf` already does internally, so `Match3Game` exposes it next to the existing `TryCellAt`.

**Subscribe in `Awake`, not `Start`.** `GameStarted` is fired from `Match3Game.Start()`, and Unity guarantees no `Start` order between two scene objects, so a HUD that subscribes in `Start` can miss the event outright with nothing in the project saying which way it falls. `MainContainer` is persistent and `GameContainer` registers in `Awake`, so there is nothing to wait for.

A new `GameHud.prefab` rather than filling in the existing `Hud.prefab`, which `MainScene` also instances for the lives strip.

### 4. Level end

`LevelEndController` in `GameScene` holds all three popups as inactive instances - no instantiation, and each is reachable in the editor without entering play. It subscribes `GameEnded` and:

- on a clear, calls `UserDataLoader.AdvanceLevel()` **then** shows the success popup for the current A/B variant. Committing progress at the win rather than on the button press means a player who quits to the menu keeps the level they earned. That retires `GameLoader.LoadNextLevel`, whose advance would now double up: the success popup's Next Level button calls `LoadCurrentLevel`.
- on a loss, calls the fail popup's existing `Show(isTimedLevel)` with `GameEnded.Limit`, which is what the serialized `_isTimedLevel` flag was standing in for.

**The A/B test is a prefab swap.** `LevelEndController` resolves `RemoteConfigService.GetGameEndPopupVariant()` and shows `LevelEndSuccessPopup` for `A` or `LevelEndSuccessPopupB` for `B`. Both prefabs carry the same `LevelEndSuccessPopupView` and the same two buttons and differ only in dressing, so the controller holds a two-entry serialized array indexed by the variant and **no code branches on it**. That is the whole point of keeping it: it proves the remote-config path end to end - fetch, default, session stability, a visibly different screen - without a second popup class to maintain. The variant is fetched once by `AppBootstrap` and cached, so there is no async work here and a failed or slow fetch silently plays as `A`.

`GameContainer` builds the objective from `LevelList` + `UserDataLoader.CurrentLevel` and registers `GameSession` with it, applying the `RoundSeconds` fallback. The A/B TODO in `Assets/Code/Containers/GameContainer.cs` is satisfied by the controller rather than by the container: resolving the variant is popup wiring, and the container has no popup to configure.

The success popup's score gets the same count-up helper as `ScoreView`, so the number climbs into the popup instead of snapping.

### 5. Menu

- Attach `PlayButtonView` to `Button_Play.prefab` and assign its label, images and the green/red sprite and material sets. The script exists and works; nothing references it.
- `MainMenuView` gains the title and a quit button. The entrance animation is Plan 4's.

### 6. Dropped and deferred

- **Dropped: `HighScoreService` and a high-score list.** Level progression replaced score-chasing as the reason to keep playing, and the per-level target score is the number that matters. The `Names` / `Scores` / `Dates` lists in `UserData` stay unused rather than being half-filled.
- **Scaled down: the RemoteConfig A/B end popup.** The original pair of layouts was Continue against Play Again + Home, which only made sense for one result screen serving both outcomes. With a win screen and a loss screen, the buttons follow from the outcome and Retry is not an A/B choice, so the test is now two dressings of the win screen. Kept as a proof of concept rather than a real experiment: there is no analytics event behind it, and nothing measures which variant converts.
- **Deferred to Plan 4:** a `UIScreen` base with entrance and exit transitions, and the menu flourish.
- **Still deferred:** making the level slots selectable. There is one authored list and the player plays the level they are on.

---

## Files touched

- new: `Assets/Code/Match3/Core/LevelObjective.cs` (`LevelLimit`, `LevelOutcome`, `LevelObjective`)
- new: `Assets/Code/Match3/UI/Hud/GameHud.cs`, `ScoreView.cs`, `TimerView.cs`, `MovesView.cs`, `ComboPopup.cs`
- new: `Assets/Code/Match3/UI/LevelEnd/LevelEndController.cs` (outcome routing plus the A/B variant swap)
- new: `Assets/Prefabs/Hud/GameHud.prefab`, `ComboPopup.prefab`
- new: `Assets/Tests/EditMode/LevelObjectiveTests.cs`
- edit: `Assets/Code/Data/LevelList.cs` (`LevelDefinition` fields, `ObjectiveOf`) + `Assets/Data/LevelList.asset`
- edit: `Assets/Code/Match3/Runtime/GameSession.cs` (objective, moves, `Cleared`)
- edit: `Assets/Code/Match3/Runtime/Match3Game.cs` (`_limitReached`, move spend, outcome before shuffle, `WorldOf`)
- edit: `Assets/Code/Events.cs` (`GameStarted`, `GameEnded`, new `MovesChanged`)
- edit: `Assets/Code/Containers/GameContainer.cs` (build the objective; its A/B TODO moves to `LevelEndController`)
- edit: `Assets/Code/GameLoader.cs` (retire `LoadNextLevel`)
- edit: `Assets/Code/Match3/UI/LevelEnd/LevelEndSuccessPopupView.cs` (count-up, `LoadCurrentLevel`)
- edit: `Assets/Code/Match3/UI/Menu/MainMenuView.cs` (title, quit)
- edit: `Assets/Prefabs/MainMenu/Button_Play.prefab` (attach `PlayButtonView`)
- edit: `Assets/Scenes/MainScene.unity`, `Assets/Scenes/GameScene.unity`

## Done when

- A timed level and a moves level both play to a win and to a loss without touching the editor between screens.
- The HUD shows score, goal, and either the clock or the move count, chosen by the level.
- Clearing a level advances progress even if the player goes to the menu instead of pressing Next Level; losing does not.
- Forcing either A/B variant shows the matching success popup, and a timed-out or failed fetch plays as `A`.
- `LevelObjectiveTests` covers cleared, failed and in-progress for both limits and runs headless.
- No console errors across `InitScene` -> `MainScene` -> `GameScene` -> popup -> `MainScene`.

---

## To-do list

- [ ] Add `LevelObjective`, `LevelLimit` and `LevelOutcome` to `Match3.Core`, checking cleared before failed
- [ ] Write `LevelObjectiveTests`: cleared on target, cleared on the last move or second, failed on time, failed on moves, in progress, zero-target guard
- [ ] Extend `LevelDefinition` with `Limit` / `Seconds` / `Moves` / `TargetScore`, add `LevelList.ObjectiveOf`, and ramp the mock data
- [ ] Author the ten levels in `Assets/Data/LevelList.asset` as a mix of timed and moves levels
- [ ] Rework `GameSession` onto the objective: `MovesRemaining`, `ConsumeMove`, `LimitReached`, `Cleared`, time counting down only on a timed level
- [ ] Reshape `GameStarted` and `GameEnded` and add `MovesChanged` in `Events.cs`
- [ ] `Match3Game`: `_limitReached`, spend a move per accepted swap, publish `TimeChanged` only on timed levels
- [ ] `Match3Game.OnDrained`: decide the level before the deadlock shuffle, and report the outcome from `Finish`
- [ ] Expose cell-to-world on `Match3Game` for the combo popup
- [ ] `GameContainer`: build the objective from `LevelList` + `UserDataLoader.CurrentLevel` with the `RoundSeconds` fallback, and hand its A/B TODO to `LevelEndController`
- [ ] Build `GameHud.prefab` and `GameHud`, subscribing in `Awake` and switching timer vs. moves by limit
- [ ] Implement `ScoreView` with exponential convergence plus the `score / target` goal readout and fill
- [ ] Implement `TimerView` and `MovesView`
- [ ] Implement the pooled `ComboPopup` at the match location, scaled by cascade tier
- [ ] Add all three LevelEnd popups to `GameScene` as inactive instances
- [ ] Implement `LevelEndController`: show by outcome, `AdvanceLevel` on a clear, pass the limit to the fail popup
- [ ] Pick the success popup from `GetGameEndPopupVariant()` via a variant-indexed array, and verify both variants forced
- [ ] Point the success popup's Next Level at `LoadCurrentLevel` and retire `GameLoader.LoadNextLevel`
- [ ] Give the success popup the shared score count-up
- [ ] Attach `PlayButtonView` to `Button_Play.prefab` and assign its sprite and material sets
- [ ] Add the title and quit button to `MainMenuView` in `MainScene`
- [ ] Verify both level kinds end both ways, that progress survives a quit to menu, and that the console is clean
