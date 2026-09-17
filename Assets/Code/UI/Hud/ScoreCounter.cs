using UnityEngine;

namespace Code.UI
{
    // A score readout that chases its total instead of snapping to it. Shared by the HUD and the
    // result popup so the number behaves the same in both.
    //
    // Exponential convergence rather than a fixed points-per-second: a fixed rate visibly lags once
    // the backlog ramp starts feeding tiers faster, and restarting a tween per change stutters. It is
    // also frame-rate independent, which a plain Lerp per frame is not.
    public struct ScoreCounter
    {
        private float _shown;
        private int _target;

        public int Target => _target;

        // Floored, so the readout never shows a point that has not been awarded yet.
        public int Shown => (int)_shown;

        public bool IsSettled => Mathf.Abs(_target - _shown) < 0.5f;

        public void SetTarget(int target) => _target = Mathf.Max(0, target);

        public void SnapTo(int value)
        {
            _target = Mathf.Max(0, value);
            _shown = _target;
        }

        // Returns true only when the displayed integer changed, so a view can skip the text rebuild
        // on the frames where it would write the same string back.
        public bool Tick(float deltaTime, float rate)
        {
            int before = Shown;

            if (IsSettled)
            {
                _shown = _target;
                return Shown != before;
            }

            _shown = Mathf.Lerp(_shown, _target, 1f - Mathf.Exp(-Mathf.Max(0.01f, rate) * deltaTime));

            if (Mathf.Abs(_target - _shown) < 0.5f)
            {
                _shown = _target;
            }

            return Shown != before;
        }
    }
}
