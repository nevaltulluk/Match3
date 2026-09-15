using System.Collections.Generic;
using DG.Tweening;
using Match3.Sim;
using UnityEngine;

namespace Code.Gameplay
{
    // The only file in the project that touches DOTween, and the only owner of a tween handle.
    // Methods are named for intent rather than for the tween they happen to use, so the feel can be
    // retuned without anything else noticing.
    public sealed class BoardAnimator : MonoBehaviour
    {
        // Three channels, killed independently.
        //
        // Move is the one retargeting restarts constantly, and it is the only one arrival is allowed
        // to wait on. Effect carries a pop or a morph. Squash carries the landing deformation, and it
        // is separate from Move on purpose: while the squash lived on the same handle as the fall, a
        // piece that had physically landed still counted as animating, and the whole cascade sat
        // waiting for a cosmetic wobble to finish.
        private readonly Dictionary<int, Tween> _move = new Dictionary<int, Tween>();
        private readonly Dictionary<int, Tween> _effect = new Dictionary<int, Tween>();
        private readonly Dictionary<int, Tween> _squash = new Dictionary<int, Tween>();
        private readonly List<Tween> _draining = new List<Tween>();

        private SimTimings _timings = SimTimings.Default();
        private BoardFeel _feel = new BoardFeel();
        private float _cellSize = 1f;
        private Tween _shake;

        public void Configure(SimTimings timings) => _timings = timings;

        // Cell size comes in with the feel because every cosmetic distance is authored in cells.
        public void ApplyFeel(BoardFeel feel, float cellSize)
        {
            if (feel != null)
            {
                _feel = feel;
            }

            _cellSize = Mathf.Max(0.0001f, cellSize);
        }

        public float FallStaggerSeconds => _feel.FallStaggerSeconds;

        public float EntranceStaggerSeconds => _feel.EntranceStaggerSeconds;

        public int MaxStaggeredFalls => _feel.MaxStaggeredFalls;

        public bool IsAnimating(int pieceId) =>
            Alive(_move, pieceId) || Alive(_effect, pieceId) || Alive(_squash, pieceId);

        // The honest question for arrival: is anything still moving this piece? A pop, a morph or a
        // landing squash only deform it in place, so none of them may delay the next tier.
        public bool IsMoving(int pieceId) => Alive(_move, pieceId);

        // Swaps and reverts are the same motion, so they share a duration.
        public void Swap(PieceView view, Vector3 to, float speed)
        {
            Move(view, to, _timings.SwapSeconds, speed, _feel.SwapEase);
        }

        // Restarts from wherever the sprite currently is rather than from the cell it was supposed
        // to be leaving, which is what makes retargeting a piece already in flight look continuous.
        public void Fall(PieceView view, Vector3 to, float speed, float delay = 0f)
        {
            KillMove(view.PieceId);
            KillSquash(view.PieceId);

            int cells = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(view.Home.y - to.y) / _cellSize));
            float moveDuration = Duration(_timings.FallSeconds(cells), speed);

            view.transform.localScale = Vector3.one;

            Sequence fall = DOTween.Sequence().SetTarget(view);
            if (delay > 0f)
            {
                fall.AppendInterval(Duration(delay, speed));
            }

            fall.Append(Home(view, to, moveDuration).SetEase(_feel.FallEase));

            // A callback rather than another leg of this sequence: the squash must not be part of
            // what "still moving" means, and a fall interrupted in mid-air must not land at all.
            fall.AppendCallback(() => Land(view, speed));

            Track(_move, view.PieceId, fall);
        }

        public void Spawn(PieceView view, Vector3 from, Vector3 to, float speed, float delay = 0f)
        {
            view.Home = from;
            Fall(view, to, speed, delay);
        }

        // Anticipation then destruction, as two legs rather than one pop. The first is small enough
        // to stay inside the cell, the second is short enough that gravity has already started by
        // the time it finishes.
        public void Pop(PieceView view, float speed)
        {
            KillEffect(view.PieceId);
            KillSquash(view.PieceId);

            float anticipation = Duration(_feel.MatchAnticipationSeconds, speed);
            float destroy = Duration(Mathf.Max(0.01f, _feel.DestroySeconds), speed);

            view.transform.localScale = Vector3.one;

            Sequence pop = DOTween.Sequence().SetTarget(view);

            if (anticipation > 0f)
            {
                pop.Append(view.transform.DOScale(_feel.MatchPopScale, anticipation).SetEase(Ease.OutQuad));
            }

            pop.Append(view.transform.DOScale(_feel.DestroyEndScale, destroy).SetEase(Ease.InQuad));
            pop.Join(Fade(view, 0f, destroy).SetEase(Ease.InQuad));

            Track(_effect, view.PieceId, pop);
        }

        // A TNT is created in place, so it must not read as one piece dying and another arriving.
        // The overshoot on the way back up is the reward.
        public void MorphToSpecial(PieceView view, Sprite sprite, float speed)
        {
            KillEffect(view.PieceId);
            KillSquash(view.PieceId);

            float total = Duration(Mathf.Max(0.05f, _feel.SpecialCreateSeconds), speed);

            Sequence morph = DOTween.Sequence().SetTarget(view);
            morph.Append(view.transform.DOScale(_feel.SpecialShrinkScale, total * 0.3f).SetEase(Ease.InQuad));
            morph.AppendCallback(() =>
            {
                if (view != null)
                {
                    view.Sprite = sprite;
                }
            });
            morph.Append(view.transform.DOScale(_feel.SpecialOvershootScale, total * 0.42f).SetEase(Ease.OutQuad));
            morph.Append(view.transform.DOScale(Vector3.one, total * 0.28f).SetEase(Ease.OutQuad));

            Track(_effect, view.PieceId, morph, () => ResetScale(view));
        }

        // The one piece of feedback with no matching board change: the swap never happened, so the
        // sprites lean towards each other and come back.
        public void RejectShake(PieceView view, Vector3 towards, float speed)
        {
            KillMove(view.PieceId);

            Vector3 home = view.Home;
            Vector3 lean = home + Vector3.ClampMagnitude(towards - home, _feel.RejectLeanCells * _cellSize);
            float duration = Duration(_timings.SwapSeconds, speed);

            Sequence shake = DOTween.Sequence().SetTarget(view);
            shake.Append(Home(view, lean, duration * 0.45f).SetEase(Ease.OutQuad));
            shake.Append(Home(view, home, duration * 0.55f).SetEase(Ease.OutBack));

            Track(_move, view.PieceId, shake);
        }

        // Screen feedback for a detonation. Not stacked: a TNT clears a dozen cells in one tier, and
        // a dozen overlapping shakes is a camera fault rather than an explosion.
        public void Shake(Transform target)
        {
            if (target == null
                || _feel.DetonationShakeCells <= 0f
                || _feel.DetonationShakeSeconds <= 0f
                || (_shake != null && _shake.IsActive()))
            {
                return;
            }

            Vector3 home = target.localPosition;

            _shake = target
                .DOShakePosition(_feel.DetonationShakeSeconds, _feel.DetonationShakeCells * _cellSize, 14, 90f, false, true)
                .SetTarget(target)
                .OnKill(() =>
                {
                    if (target != null)
                    {
                        target.localPosition = home;
                    }
                });
        }

        public void SnapTo(PieceView view, Vector3 to)
        {
            KillMove(view.PieceId);
            view.Home = to;
        }

        public void Kill(int pieceId)
        {
            KillMove(pieceId);
            KillEffect(pieceId);
            KillSquash(pieceId);
        }

        public void KillAll()
        {
            KillAll(_move);
            KillAll(_effect);
            KillAll(_squash);

            if (_shake != null && _shake.IsActive())
            {
                _shake.Kill();
            }

            _shake = null;
        }

        // Squash on impact, recover with a hint of overshoot. Small numbers on purpose: every piece
        // in a refill lands, so anything dramatic here turns a cascade into a wobble.
        private void Land(PieceView view, float speed)
        {
            if (view == null || _feel.LandingSquashSeconds <= 0f)
            {
                return;
            }

            KillSquash(view.PieceId);

            Vector3 squash = new Vector3(_feel.LandingStretchX, _feel.LandingSquashY, 1f);
            float into = Duration(_feel.LandingSquashSeconds, speed);
            float back = Duration(_feel.LandingRecoverSeconds, speed);

            Sequence land = DOTween.Sequence().SetTarget(view);
            land.Append(view.transform.DOScale(squash, into).SetEase(Ease.OutQuad));
            land.Append(view.transform.DOScale(Vector3.one, back).SetEase(_feel.LandingRecoverEase));

            Track(_squash, view.PieceId, land, () => ResetScale(view));
        }

        private void Move(PieceView view, Vector3 to, float seconds, float speed, Ease ease)
        {
            KillMove(view.PieceId);
            Track(_move, view.PieceId, Home(view, to, Duration(seconds, speed)).SetEase(ease));
        }

        // The speed multiplier is applied per tween, never through DOTween.timeScale, which would
        // drag the HUD and every popup along with the board.
        private static float Duration(float seconds, float speed) => seconds / Mathf.Max(0.01f, speed);

        // Tweens Home rather than the transform, so an input nudge can ride on top without the
        // tween fighting it and without arrival detection seeing the finger's offset.
        private static Tweener Home(PieceView view, Vector3 to, float duration)
        {
            return DOTween.To(() => view.Home, value => view.Home = value, to, duration).SetTarget(view);
        }

        // Alpha only. A piece can be carrying the selection tint when it is matched, and dropping the
        // whole colour to clear would flash it white on the way out.
        private static Tweener Fade(PieceView view, float to, float duration)
        {
            return DOTween.To(
                    () => view.Tint.a,
                    alpha =>
                    {
                        Color tint = view.Tint;
                        tint.a = alpha;
                        view.Tint = tint;
                    },
                    to,
                    duration)
                .SetTarget(view);
        }

        private static void ResetScale(PieceView view)
        {
            if (view != null)
            {
                view.transform.localScale = Vector3.one;
            }
        }

        private static void Track(Dictionary<int, Tween> channel, int pieceId, Tween tween, TweenCallback onKill = null)
        {
            tween.OnKill(() =>
            {
                onKill?.Invoke();

                if (channel.TryGetValue(pieceId, out Tween tracked) && tracked == tween)
                {
                    channel.Remove(pieceId);
                }
            });

            channel[pieceId] = tween;
        }

        private static bool Alive(Dictionary<int, Tween> channel, int pieceId)
        {
            return channel.TryGetValue(pieceId, out Tween tween) && tween != null && tween.IsActive();
        }

        private void KillMove(int pieceId) => Kill(_move, pieceId);

        private void KillEffect(int pieceId) => Kill(_effect, pieceId);

        private void KillSquash(int pieceId) => Kill(_squash, pieceId);

        private static void Kill(Dictionary<int, Tween> channel, int pieceId)
        {
            if (!channel.TryGetValue(pieceId, out Tween tween))
            {
                return;
            }

            channel.Remove(pieceId);

            if (tween != null && tween.IsActive())
            {
                tween.Kill();
            }
        }

        // Emptied before killing anything: Kill fires OnKill synchronously, and those callbacks
        // write back into this very dictionary.
        private void KillAll(Dictionary<int, Tween> channel)
        {
            _draining.Clear();
            _draining.AddRange(channel.Values);
            channel.Clear();

            for (int i = 0; i < _draining.Count; i++)
            {
                if (_draining[i] != null && _draining[i].IsActive())
                {
                    _draining[i].Kill();
                }
            }

            _draining.Clear();
        }

        private void Awake()
        {
            DOTween.Init(recycleAllByDefault: false, useSafeMode: true);
        }

        private void OnDestroy() => KillAll();
    }
}
