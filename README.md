# Match3Voodoo

A match-3 game built in Unity 6000.0.35f1. Levels are either timed or move-limited, both judged
against a score target; matches of four or more leave a TNT behind, cascades multiply, and the
board reshuffles rather than deadlocking.

## Running it

Open the project in **Unity 6000.0.35f1** and press Play from `Assets/Scenes/InitScene.unity`.

InitScene is the only valid entry point. It hosts `MainContainer`, which registers every
persistent service and survives on `DontDestroyOnLoad`; entering play from `MainScene` or
`GameScene` directly leaves those services unresolvable. Both scenes say so in the console
rather than failing with a null reference.

| Scene | What it is |
| --- | --- |
| `InitScene` | Service registration, boot, and the loading bar. Loads `MainScene` when ready. |
| `MainScene` | Main menu: level select, lives, play. |
| `GameScene` | A round. |

## Tests

The suite is EditMode only and lives in `Assets/Tests/EditMode`. Open **Window > General > Test
Runner**, pick the EditMode tab, and Run All. Everything under test is engine-free, so the suite
runs in a couple of seconds and needs no play mode.

`Match3.Core.Tests` covers board rules, matching, cascades, scoring, TNT and deadlock recovery.
`Match3.Sim.Tests` covers playback timing and the input gate, and includes randomised soak tests
that drive thousands of moves and assert the view never disagrees with the board.

## Layout

| Path | Assembly | What lives there |
| --- | --- | --- |
| `Assets/Code/Match3/Core` | `Match3.Core` | Game rules. No `UnityEngine` reference. |
| `Assets/Code/Match3/Sim` | `Match3.Sim` | Playback timing and input legality. No `UnityEngine` reference. |
| `Assets/Code/Gameplay` | `Assembly-CSharp` | The round: controller, board view, input, animation. |
| `Assets/Code/UI` | `Assembly-CSharp` | HUD, menu, level-end popups, loading bar. |
| `Assets/Code/Services` | `Assembly-CSharp` | Config, saves, addressables, audio, lives, remote config. |
| `Assets/Code/Containers` | `Assembly-CSharp` | Service registration, one container per scene scope. |
| `Assets/Tests/EditMode` | `Match3.*.Tests` | The suite. |

Folders match namespaces, minus the `Assets/Code` and `Services` prefixes: `Assets/Code/UI/Hud`
is `Code.UI`, `Assets/Code/Services/Lives` is `Code.Lives`. `Match3/` is reserved for the two
assemblies that set a `rootNamespace` in their asmdef.

## Architecture

See [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md) for how Core, Sim and the Unity layer divide the
work, and [Docs/ADR](Docs/ADR) for the decisions behind the shape it has.
