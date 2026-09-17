# ADR 0004 - SimTimings and BoardFeel are separate

**Status:** accepted

## Context

Animation numbers fall into two groups that look alike and behave nothing alike.

How long a swap takes decides when the board will accept the next input, so it changes what the
player can do. How far a piece squashes when it lands does not.

If both sit in one ScriptableObject, an artist nudging a scale value is editing a gameplay
parameter, and a headless test either has to load a Unity asset or test against numbers the
shipped game does not use.

## Decision

Two homes, split on whether the value affects what the player can do.

**`SimTimings`** is a plain struct in `Match3.Sim`: swap duration, fall duration per cell, the
cascade gap, the clear-to-fall delay, the playback speed cap. It has a `Default()` and is
overridden from `GameConfig.json`, so it is remote-tunable.

**`BoardFeel`** is a ScriptableObject in the Unity layer: scales, eases, punch amounts, particle
counts, colour tints. It is authored in the Inspector.

## Consequences

A headless test constructs `SimTimings.Default()` and measures the same pacing the shipped game
has, with no Unity asset involved.

Gameplay pacing is tunable remotely without a build; cosmetic feel is tunable by an artist
without touching config.

The boundary needs judgement on new values, and the test is always the same one: does changing it
change what the player can do, or only what they see.
