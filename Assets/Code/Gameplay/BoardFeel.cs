using System;
using DG.Tweening;
using UnityEngine;

namespace Code.Gameplay
{
    // Every cosmetic number the board uses, in one Inspector block on BoardView. Durations that
    // gameplay waits on are deliberately not here - the headless sim has to agree with the view on
    // those, so they live in SimTimings and come from GameConfig.json:
    //
    //   swapDuration          -> SimTimings.SwapSeconds
    //   fallDurationPerCell   -> SimTimings.FallSecondsPerCell
    //   maxFallDuration       -> SimTimings.MaxFallSeconds
    //   clearToFall / cascade -> SimTimings.ClearToFallSeconds, CascadeSeconds
    //
    // Nothing in this file is allowed to hold gameplay up.
    [Serializable]
    public sealed class BoardFeel
    {
        [Header("Swap")]
        [Tooltip("Ease-out reads as responsive. An ease-in-out on a 0.14s move reads as floaty.")]
        public Ease SwapEase = Ease.OutQuad;

        [Tooltip("How far an illegal swap leans towards its target, in cells.")]
        [Range(0.05f, 0.5f)]
        public float RejectLeanCells = 0.2f;

        [Header("Match clear")]
        [Tooltip("Anticipation pop before the piece dies.")]
        [Range(0.02f, 0.2f)]
        public float MatchAnticipationSeconds = 0.085f;

        [Tooltip("Peak of the anticipation. Past ~1.15 a matched piece starts covering its neighbours.")]
        [Range(1f, 1.3f)]
        public float MatchPopScale = 1.1f;

        [Tooltip("Shrink and fade out. Runs while the pieces above are already falling.")]
        [Range(0.05f, 0.3f)]
        public float DestroySeconds = 0.157f;

        [Tooltip("Scale the piece shrinks to before the view is recycled.")]
        [Range(0f, 0.6f)]
        public float DestroyEndScale = 0.2f;

        [Header("Fall")]
        [Tooltip("Accelerating, not eased at both ends: a falling piece should not slow down as it lands.")]
        public Ease FallEase = Ease.InQuad;

        [Tooltip("Delay per piece already landing below this one in the same column.")]
        [Range(0f, 0.06f)]
        public float FallStaggerSeconds = 0.022f;

        [Tooltip("Cap on the stagger rank, so a full-column refill does not trail off down the board.")]
        [Range(0, 8)]
        public int MaxStaggeredFalls = 4;

        [Tooltip("Per-row delay on the opening drop only. The intro is allowed to be theatrical.")]
        [Range(0f, 0.15f)]
        public float EntranceStaggerSeconds = 0.061f;

        [Header("Landing")]
        [Range(1f, 1.3f)]
        public float LandingStretchX = 1.12f;

        [Range(0.75f, 1f)]
        public float LandingSquashY = 0.88f;

        [Range(0.01f, 0.1f)]
        public float LandingSquashSeconds = 0.055f;

        [Tooltip("The piece springs back past its own height before settling. This is the bounce.")]
        [Range(1f, 1.25f)]
        public float LandingReboundStretchY = 1.09f;

        [Range(0.01f, 0.2f)]
        public float LandingReboundSeconds = 0.066f;

        [Tooltip("Squash-and-spring cycles per landing. One reads as an impact, two as a bounce.")]
        [Range(1, 3)]
        public int LandingBounces = 2;

        [Tooltip("How much of the previous bounce the next one keeps, in both size and length.")]
        [Range(0.2f, 0.9f)]
        public float LandingBounceDecay = 0.45f;

        [Range(0.03f, 0.2f)]
        public float LandingRecoverSeconds = 0.085f;

        [Tooltip("A touch of overshoot on the last leg, so the piece settles rather than stops.")]
        public Ease LandingRecoverEase = Ease.OutBack;

        [Tooltip("Fall distance in cells that lands at full strength. A one-cell hop must not bounce like a drop from off-board.")]
        [Range(1, 8)]
        public int LandingFullImpactCells = 3;

        [Tooltip("How much bounce the shortest possible fall keeps.")]
        [Range(0f, 1f)]
        public float LandingShortFallImpact = 0.5f;

        [Header("Special piece")]
        [Range(0.1f, 1f)]
        public float SpecialShrinkScale = 0.6f;

        [Range(1f, 1.4f)]
        public float SpecialOvershootScale = 1.15f;

        [Range(0.1f, 0.5f)]
        public float SpecialCreateSeconds = 0.315f;

        [Tooltip("Camera kick when a TNT goes off, in cells. The grid still has to stay readable through it.")]
        [Range(0f, 0.5f)]
        public float DetonationShakeCells = 0.22f;

        [Range(0.05f, 0.6f)]
        public float DetonationShakeSeconds = 0.363f;

        [Tooltip("Direction changes over the shake. Low reads as a sway, high as a rattle.")]
        [Range(4, 40)]
        public int DetonationShakeVibrato = 18;

        [Tooltip("Camera twist on top of the kick, in degrees. Most of the punch for the least travel - and it never pushes the board off-screen.")]
        [Range(0f, 3f)]
        public float DetonationShakeDegrees = 0.7f;

        [Header("Particles")]
        [Tooltip("A normal clear: pop plus crumbs, kept inside its own cell.")]
        public PopFxProfile NormalPop = PopFxProfile.Normal();

        [Tooltip("A TNT going off. Allowed to be bigger, not allowed to be longer.")]
        public PopFxProfile SpecialPop = PopFxProfile.Special();
    }

    // Everything a burst needs, in cells rather than world units so the board can be resized
    // without retuning. PopFxPool writes these onto the pooled instance once, which is what lets
    // the authored effects keep their materials and meshes while their emission stops being
    // scene-sized. Min/max pairs are the randomisation: the particle system draws per particle.
    [Serializable]
    public struct PopFxProfile
    {
        [Tooltip("Particles per burst, split across the effect's systems.")]
        [Range(1, 64)]
        public int Count;

        [Range(0.05f, 1.5f)]
        public float LifetimeMin;

        [Range(0.05f, 1.5f)]
        public float LifetimeMax;

        [Tooltip("Outward speed in cells per second. Speed x lifetime is roughly the burst radius.")]
        public float SpeedMin;

        public float SpeedMax;

        [Tooltip("Particle size in cells.")]
        public float SizeMin;

        public float SizeMax;

        [Tooltip("Radius the burst spawns across, in cells.")]
        public float StartRadiusCells;

        [Tooltip("Downward pull in cells per second squared, so the crumbs fall rather than hang.")]
        public float Gravity;

        [Tooltip("Spin in turns per second, randomised per particle and in either direction.")]
        public float SpinTurnsPerSecond;

        // 1.9 x 0.34 is a hair over half a cell at the very fastest, which is the readability
        // budget: crumbs from one match must not reach into the neighbouring cells.
        public static PopFxProfile Normal()
        {
            return new PopFxProfile
            {
                Count = 6,
                LifetimeMin = 0.2f,
                LifetimeMax = 0.34f,
                SpeedMin = 1f,
                SpeedMax = 1.9f,
                SizeMin = 0.2f,
                SizeMax = 0.4f,
                StartRadiusCells = 0.12f,
                Gravity = 3.5f,
                SpinTurnsPerSecond = 0.6f
            };
        }

        public static PopFxProfile Special()
        {
            return new PopFxProfile
            {
                Count = 18,
                LifetimeMin = 0.22f,
                LifetimeMax = 0.42f,
                SpeedMin = 2f,
                SpeedMax = 4.2f,
                SizeMin = 0.24f,
                SizeMax = 0.52f,
                StartRadiusCells = 0.18f,
                Gravity = 3f,
                SpinTurnsPerSecond = 1f
            };
        }
    }
}
