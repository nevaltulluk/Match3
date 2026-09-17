# ADR 0003 - The round keeps two score totals

**Status:** accepted

## Context

`SwapResolver` scores an entire cascade in one call, before any of it has been drawn. If the HUD
read that number directly, the score would jump to its final value while the player is still
watching the first tier pop - the payoff arrives before the thing it is paying off.

Showing the animated number instead creates the opposite problem: when the clock runs out
mid-cascade, points the player earned but has not finished watching would be thrown away.

## Decision

`GameSession` keeps both.

- `Resolved` is core truth. It moves the instant `SwapResolver` returns.
- `Displayed` trails it, advancing as each tier is actually presented, and is clamped so it can
  never overtake `Resolved`.

The HUD reads `Displayed`. The level outcome and the saved best score read `Resolved`.

## Consequences

The number on screen climbs with what the player is watching, and nothing earned is lost to an
animation that was still draining when the limit ran out.

`Objective.Evaluate` is called against `Resolved`, so a cascade that finishes after the last
second still counts toward clearing the level.

The cost is that two totals must be kept in step. `Grant` clamps to `Resolved`, and the end of a
round flushes the remainder in one go, so they always converge.
