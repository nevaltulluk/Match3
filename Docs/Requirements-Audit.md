# Requirements Audit and To-do

Brief checked against the project as it stands. Plans 1 and 2 are built; Plan 3 (game loop and UI) and Plan 4 (feel, audio, polish) are untouched, and that is where every gap sits.

## Requirement by requirement

| # | Requirement | Status | Where it stands |
|---|---|---|---|
| 1 | Grid of pieces in different colours | Met | `Board`, `BoardFiller`, `PieceVisualCatalog`, sprite prefabs under `Assets/Prefabs/Pieces/` |
| 2 | Swap adjacent pieces, drag **and** tap | Met | `BoardInput` handles both gestures over one pointer, selection keyed by piece id |
| 3 | Line of 3+ in a row or column clears | Met | `MatchFinder` + `Match3Rules.MinMatch`, covered by EditMode tests |
| 4 | Board collapses, pieces fall, new ones spawn from the top | Met | `CollapseResolver`, `BoardFiller`, `BoardView` reconciling against the board |
| 5 | Score system, each match increases the score | Met | Scored in `ScoreRules`, counted up in `ScoreView`, and floated over the match itself by `ComboPopup` |
| 6 | Time-based mode, highest score in a limited duration | Met | Timed levels are score attack: the clock runs in `TimerView`, the bar fills towards the stored best, and beating it is announced live and persisted |
| 7 | Game loop: main menu, gameplay, result screen with score | Met | Menu -> level -> `LevelEndController` routing to the win or loss screen, score counting up into it, and buttons back to the menu or into the next level |

The first audit found 5, 6 and 7 failing for one shared reason: the round was fully simulated and scored, but no UI was listening. That is what the work below closed.

## P0 - close the loop (done)

- [x] `LevelObjective` / `LevelLimit` / `LevelOutcome` in `Match3.Core`, cleared checked before failed, zero target meaning score attack
- [x] `LevelObjectiveTests` - eight cases across both modes, part of the 128 that pass headless
- [x] `LevelDefinition` carries the limit, seconds, moves and target; `LevelList.ObjectiveOf` builds the objective with the config fallback; the ten levels in `LevelList.asset` alternate the two modes
- [x] Best score per level persisted in `UserData.BestScores`, replacing the never-filled `Names`/`Scores`/`Dates`
- [x] `GameSession` runs on the objective: move budget, `LimitReached`, `Outcome`, clock only on a timed level
- [x] `GameStarted` carries the objective, level and best score; `GameEnded` carries the outcome; `MovesChanged` added; `MatchCleared` carries its points
- [x] `Match3Game` spends a move per accepted swap and per detonation, decides the round before the deadlock shuffle, and reports the outcome
- [x] `GameContainer` builds the objective from `LevelList` + `UserDataLoader.CurrentLevel`
- [x] `GameHud`, `ScoreView`, `TimerView`, `MovesView` and a pooled `ComboPopup`, all in `GameScene` and wired
- [x] `LevelEndController` in `GameScene` with the three popups as inactive instances, the A/B variant lookup, and progress committed at the win
- [x] Both end popups take a `LevelEndSummary` and count the score up into the screen

Remaining, and they need the editor open rather than more code:

- [ ] Play the loop once per mode and confirm it reads well: `InitScene` -> menu -> timed level -> score screen -> menu -> move level -> lose -> retry.
- [ ] Nudge the HUD layout. It was built to sane numbers for a 1125x2436 portrait canvas, not to taste, and the bars use the built-in UI sprite rather than the Sweet Land GUI art.
- [ ] Assign the optional popup slots the builder could not identify by name: `_headerText` and `_bestText` on both success prefabs, `_targetText` on the fail prefab. They are null-tolerant, so the screens work without them.

## P1 - evaluation criteria (feel, polish, error-free)

- [ ] Audio: the project has **zero audio files**. Not a requirement - the brief only says you are free to pick art or audio assets, and that it will evaluate how that selection and integration contribute to a cohesive, polished experience. Shipping silent breaks nothing, but it leaves the audio half of that sentence with nothing to assess, and it costs feel on a genre where every good example is audio-driven. Source CC0 clips, add an `AudioService` on `MainContainer`, subscribe it to the bus, rising pitch per cascade tier.
- [x] Combo/`+N` float at the match location off `MatchCleared` - the cheapest legibility win for cascades
- [ ] Animation feel pass on `BoardAnimator` (staggered clears, overshoot on landing, feedback scaling with cascade tier).
- [ ] FX on clear and TNT detonation using the RSGFreebies prefabs already in the project, pooled.
- [ ] Low-time pulse and a beat of board freeze before the result popup.
- [ ] Attach `PlayButtonView` to `Button_Play.prefab`. The script is written and referenced by nothing.
- [ ] Title and a quit button on the main menu.
- [ ] Cold-open the project and confirm zero console errors across all three scenes.
- [ ] Run the EditMode suite and confirm green.

## P1 - loose ends that read as unfinished work

- [x] `LivesService` and `LifeHudView` draw a lives strip that nothing ever spends - `LoadCurrentLevel` does not consume a life. Either wire it up or cut it; a half-feature costs more in review than a missing one. Wired: a life is spent on a failed level, and Play and Retry are blocked at zero.
- [ ] `LevelConfig` in `IFileLoader.cs` (`GameButtons`, `PointsEachStep`, `RepeatMode`, `GameSpeed`) is vestigial template data nothing reads. Delete it or use it.
- [ ] Level slots in the menu are drawn but not selectable. Fine as a decision, but it needs to be a stated one.
- [x] Delete `Assets/Editor/GameSceneBuilder.cs` once the wired scene is committed. It was scaffolding for building the HUD hierarchy, not a tool the game needs.
- [x] `GameContainer`'s A/B popup `TODO` is now satisfied by `LevelEndController`
- [x] `Match3Game.OnDrained` decides the round before the deadlock shuffle, so a round that ends on a dead board no longer plays a shuffle over a finished level

## P2 - submission mechanics

- [ ] Write `README.md`: architecture overview, the open-ended calls and why, asset credits, time spent. The brief asks for notes on every judgement call, and this project has several.
- [ ] Unity `6000.6.0f1` is **not an LTS release** and the brief asks for one. `6000.0.35f1` is already installed on this machine and is Unity 6 LTS, so switching is cheap - or state the choice in the README.
- [ ] Confirm Windows/Mac agnosticism: no absolute paths (`Constants.GetWritablePath` is already clean), DOTween committed under `Assets/Plugins/Demigiant` (it is), and a build produced on one machine opening on the other.
- [ ] Decide whether `Assets/UserData/userdata.json` ships in the zip; it is the editor-only save location and currently untracked.

## Resolved: two modes, one per limit type

The brief asks for "a time-based game mode where players aim for the **highest score** within a limited duration", phrased as a mode *added* to the game. So the two limits the level model already has become the two modes, and each gets the goal that suits it:

- **Timed level = score attack.** No target to clear. The round runs the clock down and the player chases the highest score; beating the stored best is the win. This is requirement 6, met literally.
- **Moves level = target score.** A fixed move budget, cleared by reaching the level's target score before the moves run out. This is the progression mode the plans were built around.

Consequences for the work below: `LevelObjective` carries the limit and an optional target, a zero target means score attack, `UserData` persists a best score per level, and the success popup's headline differs by mode (new best against target cleared).
