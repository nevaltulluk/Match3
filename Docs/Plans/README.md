# Match-3 Prototype - Implementation Plans

The architecture plan is split into four sequential phases. Each phase leaves the project in a compiling, verifiable state, and each has its own to-do list at the bottom of its file.

```mermaid
flowchart LR
    P1["Plan 1\nCore Logic, Config, Events\n(tested, no Unity deps)"] --> P2["Plan 2\nPlayable Board\n(pieces, input, state machine)"]
    P2 --> P3["Plan 3\nGame Loop and UI\n(menu, HUD, win condition,\nlevel end popups)"]
    P3 --> P4["Plan 4\nFeel, Audio and Polish\n(juice, FX, SFX, README)"]
```

- [Plan 1 - Core Logic, Config and Events](Plan-1-Core-Logic.md) - pure C# match-3 rules engine behind its own asmdef, stable piece ids, EditMode unit tests, config schema, event payloads, DOTween install.
- [Plan 2 - Playable Board](Plan-2-Playable-Board.md) - sprite piece prefabs, the pure `Match3.Sim` timing layer, `BoardView` as a reconciler, `PiecePool`, tap-tap and drag input, `Match3Game` state machine, `GameSession` timer and score.
- [Plan 3 - Game Loop and UI](Plan-3-Game-Loop-UI.md) - the level objective (a target score behind a time or move limit), main menu, HUD, the two in-scene level end popups, persistent level progression.
- [Plan 4 - Feel, Audio and Polish](Plan-4-Feel-Audio-Polish.md) - animation feel pass, RSGFreebies FX, audio service, presentation polish, cross-platform check, README with notes and time spent.

## Guiding principle

The core decides *what happens*; the Unity layer only animates what the core already decided. `SwapResolver.TrySwap` mutates the board to its final state and returns an ordered list of `ResolveStep` objects. That boundary is what makes the rules unit-testable and the presentation replaceable.

Because a move resolves instantly while its animation is still playing, **the board is the contract and the step list is choreography**. Every piece carries a stable id, the board is the authoritative id-to-cell mapping, and the view reconciles towards it rather than replaying steps as movement instructions. Anything that depends on animation *timing* - which pieces have arrived, whether an input is legal right now - lives in a third pure layer, `Match3.Sim`, so it stays headless-testable and a seed solver measures the same game players get.

## Decisions already locked in

- Pieces are **authored SpriteRenderer prefabs** built from `Assets/RSGFreebies/Textures/Blocks/*.png`. The shipped mesh block prefabs are not used (`MeshRenderer` quads with lit URP materials, which fight the 2D Renderer); their particle and FX prefabs are reused.
- **DOTween** for all tweening, isolated behind `BoardAnimator`.
- Included: EditMode unit tests, audio, TNT power-ups, and the RemoteConfig A/B end popup.
- **Levels, not one endless round.** A level is cleared by reaching a **target score** before its limit runs out, and that limit is either **time or moves**. The authored list is `Assets/Data/LevelList.asset`, progress persists in `UserDataLoader`, and winning or losing picks between two end popups rather than filling in one result screen. Details in Plan 3.
- No difficulty selector. Difficulty is a property of the level, not a menu choice: the list marks a level hard, which changes how it is drawn and which `LevelConfig` section it reads.
- **Dropped:** the high-score leaderboard. It was designed around a single score-attack round, and level progression replaced the reason to chase a total.
- **The A/B end popup is a proof of concept, not an experiment.** It picks between two dressings of the win screen - `LevelEndSuccessPopup` and `LevelEndSuccessPopupB`, one script and one button set between them - so the remote-config path is demonstrated end to end without a second popup class or any analytics behind it. The original plan's two *button layouts* stopped making sense once winning and losing got their own screens.

## Reused from the existing codebase

The service-locator `Container` / `MainContainer`, `EventBus`, `GameLoader`, `ConfigurationLoader` with Addressables, `UserDataLoader`, and `RemoteConfigService` are all extended rather than replaced. The empty `Events.cs` and `GameContainer` placeholders get filled in. `MenuContainer` stays an empty shell: every menu view needs services that outlive the scene, and all of them are already on `MainContainer`, so registering scene-scoped copies would only give them a second place to look.
