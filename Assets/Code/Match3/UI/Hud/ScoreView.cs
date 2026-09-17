using Match3.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // The score and the number the player is chasing. Which number that is follows from the level: a
    // move level chases its target, a timed level chases the best score on record. One bar and one
    // label serve both, because in both cases the question is "how far along am I".
    public sealed class ScoreView : MonoBehaviour
    {
        private const string GoalFormat = "GOAL {0:n0}";
        private const string BestFormat = "BEST {0:n0}";
        private const string NoBestLabel = "SET A BEST!";
        private const string NewBestLabel = "NEW BEST!";

        [SerializeField] private TMP_Text _scoreText;

        [Tooltip("The target on a move level, the score to beat on a timed one.")]
        [SerializeField] private TMP_Text _goalText;

        [Tooltip("Fills towards the goal. Stays empty on a first timed run, where there is no best to fill towards.")]
        [SerializeField] private Image _goalFill;

        [Tooltip("How hard the readout chases the total. Higher catches up faster.")]
        [SerializeField] private float _countUpRate = 9f;

        private ScoreCounter _counter;
        private int _goal;
        private bool _isScoreAttack;
        private bool _beatenBest;

        public void Configure(LevelObjective objective, int bestScore)
        {
            _isScoreAttack = objective.IsScoreAttack;
            _goal = _isScoreAttack ? bestScore : objective.TargetScore;
            _beatenBest = false;

            _counter.SnapTo(0);
            Write();

            if (_goalText != null)
            {
                _goalText.text = _isScoreAttack
                    ? (_goal > 0 ? string.Format(BestFormat, _goal) : NoBestLabel)
                    : string.Format(GoalFormat, _goal);
            }

            if (_goalFill != null)
            {
                _goalFill.fillAmount = 0f;
            }
        }

        // The running total from the bus. The counter, not this, decides what is on screen.
        public void SetScore(int total) => _counter.SetTarget(total);

        private void Update()
        {
            if (_counter.Tick(Time.deltaTime, _countUpRate))
            {
                Write();
            }
        }

        private void Write()
        {
            if (_scoreText != null)
            {
                _scoreText.SetText("{0}", _counter.Shown);
            }

            if (_goal <= 0)
            {
                return;
            }

            if (_goalFill != null)
            {
                _goalFill.fillAmount = Mathf.Clamp01((float)_counter.Shown / _goal);
            }

            // Announced the moment the bar tops out, which is the whole point of a score-attack round.
            if (_isScoreAttack && !_beatenBest && _counter.Shown > _goal)
            {
                _beatenBest = true;

                if (_goalText != null)
                {
                    _goalText.text = NewBestLabel;
                }
            }
        }
    }
}
