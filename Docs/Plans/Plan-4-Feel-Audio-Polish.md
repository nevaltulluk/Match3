# Plan 4 of 4 - Feel, Audio and Polish

**Goal:** the phase the brief actually grades hardest - "player experience and feel", "polish and attention to detail", "error-free implementation". The game is already functionally complete after Plan 3; this phase makes it satisfying and ships it.

**Depends on:** Plan 3 (Game Loop and UI).

---

## Scope

### 1. Animation feel pass (`BoardAnimator`)

Retune the DOTween calls written in Plan 2, all durations from the `Match3` config section:

- swap around 0.12s with a snappy ease; invalid swap swaps back with a small shake
- clear: scale punch plus fade, **staggered** across the match so it reads as a wave rather than a blink
- fall: ease-in with a slight overshoot settle, staggered per column, duration scaling with distance
- spawn: pieces slide in from above the board mask, staggered
- cascades get progressively stronger feedback as the tier rises

### 2. FX

`FxPlayer` plus `CameraShake`, using the RSGFreebies prefabs that are already in the project and were skipped in Plan 2:

- `explosion_particle`, `block_parts`, `blast_sheet` on clear
- `shock_wave`, `tnt_parts`, `tnt_sparcles_fx`, `wick_sparcles_fx` on TNT detonation
- shake amplitude scaled by cascade tier and detonation size

FX prefabs are pooled through the same pooling approach as pieces, and referenced via an `FxCatalog` ScriptableObject.

### 3. Audio

The project has **no audio at all** today. Source a CC0 pack (Kenney) and commit the clips to `Assets/Audio/`.

`AudioService` as a new global service in `Assets/Code/Containers/MainContainer.cs`:
- pooled `AudioSource`s, `Sfx` enum mapped through an `AudioCatalog` ScriptableObject
- music with fade in/out and ducking
- **rising pitch per cascade tier** - the single biggest cheap win for match-3 feel
- subscribes to `EventBus` events, so gameplay code never references audio

### 4. Presentation polish

- board entrance stagger and a 3-2-1 countdown before the limit starts running
- heartbeat SFX plus a pulse in the final 10 seconds or the last few moves
- board freeze and a beat of silence before the level end popup slides in
- background and back plates from `Assets/RSGFreebies/Textures/Backgrounds/`
- 60fps target, no `Instantiate` during play (pieces and FX both pooled)

A `UIScreen` base carries the entrance and exit transitions so the menu, the HUD and both end popups do not each reinvent them. It lands here rather than in Plan 3 because a transition is only worth writing once its timing is being tuned against the rest of the feel pass.

### 5. Cross-platform and submission

The brief requires an environment-agnostic project and explanatory notes.

- verify no absolute paths anywhere; `Constants.GetWritablePath` already uses `Path.Combine` and normalises separators
- confirm DOTween is **committed**, not just locally installed, so the project opens on a Mac without running its setup panel
- open the project cold and confirm zero console errors on `InitScene` -> `MainScene` -> `GameScene`
- `README.md` covering: architecture overview, the decisions made where the brief was open-ended, asset credits, and time spent

**Flag in the README:** the project is on Unity `6000.6.0f1`, which is not an LTS release. Either pin to Unity 6 LTS (`6000.0.x`) or state the choice explicitly, since the brief asks for a recent LTS.

Open-ended calls worth documenting: level end screens as in-scene popups rather than a separate scene; levels cleared by a target score behind either a time or a move limit, with difficulty a property of the level rather than a menu choice; no high-score leaderboard, dropped when progression replaced score attack; the A/B end popup kept as a remote-config proof of concept, reduced to two dressings of the win screen once winning and losing got their own screens; TNT from a 4+ match as the power-up; authored sprite pieces instead of the RSGFreebies mesh block prefabs; JSON for tunables and ScriptableObjects for asset references.

---

## Files touched

- new: `Assets/Code/Match3/Runtime/FxPlayer.cs`, `CameraShake.cs`, `Catalogs/FxCatalog.cs`
- new: `Assets/Code/Match3/UI/UIScreen.cs`
- new: `Assets/Code/Services/Audio/AudioService.cs`, `AudioCatalog.cs`, `Sfx.cs`
- new: `Assets/Audio/*` (sourced CC0 clips)
- new: `README.md`
- edit: `Assets/Code/Match3/Runtime/BoardAnimator.cs`
- edit: `Assets/Code/Containers/MainContainer.cs` (register `AudioService`)
- edit: `Assets/Scenes/*.unity`

## Done when

- A cascade chain is legible, punchy and audibly escalating.
- A cold project open produces zero console errors across all three scenes.
- README is written and the project is ready to zip.

---

## To-do list

- [ ] Retune swap, reject shake, staggered clear, overshoot fall and spawn timings for feel
- [ ] Scale feedback intensity with the cascade tier
- [ ] Implement `FxCatalog` and pooled `FxPlayer` using the RSGFreebies particle prefabs
- [ ] Add TNT-specific FX (shock wave, tnt parts, sparkles) on detonation
- [ ] Implement `CameraShake` scaled by cascade tier and detonation size
- [ ] Source CC0 audio (Kenney) and commit clips to `Assets/Audio`
- [ ] Implement `AudioCatalog` and `AudioService` with pooled sources and music fade
- [ ] Add rising cascade pitch and subscribe `AudioService` to `EventBus`
- [ ] Register `AudioService` in `MainContainer`
- [ ] Add board entrance stagger and a 3-2-1 countdown
- [ ] Add the low-time and low-moves pulse and heartbeat SFX
- [ ] Implement a `UIScreen` base with entrance and exit transitions, and move the menu, HUD and end popups onto it
- [ ] Add the menu entrance flourish deferred from Plan 3
- [ ] Add the board freeze beat before the level end popup
- [ ] Dress the scenes with backgrounds and back plates
- [ ] Audit for runtime `Instantiate` and confirm a stable 60fps
- [ ] Verify no absolute paths and that DOTween is committed for Mac and Windows
- [ ] Cold-open the project and confirm zero console errors across all three scenes
- [ ] Write `README.md`: architecture, open-ended decisions, asset credits, time spent
- [ ] Note the Unity `6000.6.0f1` vs LTS decision in the README
