using System.Collections.Generic;
using UnityEngine;

namespace Code.Gameplay
{
    // Nothing is instantiated during play. One prefab serves every colour because the sprite comes
    // from the catalog, which keeps the pool homogeneous - a per-colour pool would starve on a
    // board that happens to draw one colour heavily.
    public sealed class PiecePool : MonoBehaviour
    {
        [SerializeField] private PieceView _prefab;
        [SerializeField] private Transform _parent;
        [SerializeField] private int _prewarm = 96;

        private readonly Stack<PieceView> _idle = new Stack<PieceView>();
        private readonly HashSet<PieceView> _live = new HashSet<PieceView>();

        public int IdleCount => _idle.Count;

        public int LiveCount => _live.Count;

        public int Created { get; private set; }

        public void Prewarm(int count)
        {
            while (Created < count)
            {
                _idle.Push(Create());
            }
        }

        public PieceView Rent()
        {
            PieceView view = _idle.Count > 0 ? _idle.Pop() : Create();

            view.gameObject.SetActive(true);
            _live.Add(view);
            return view;
        }

        // Callers must kill the view's tweens first. A recycled view that still has a live tween
        // will resurrect somewhere it has no business being, and under constant retargeting that
        // is the single most likely source of a piece frozen in the wrong place.
        public void Return(PieceView view)
        {
            if (view == null || !_live.Remove(view))
            {
                return;
            }

            view.Release();
            view.gameObject.SetActive(false);
            view.transform.SetParent(_parent, false);
            _idle.Push(view);
        }

        private void Awake()
        {
            if (_parent == null)
            {
                _parent = transform;
            }

            Prewarm(_prewarm);
        }

        private PieceView Create()
        {
            PieceView view = Instantiate(_prefab, _parent);
            view.gameObject.SetActive(false);
            Created++;
            return view;
        }
    }
}
