using UnityEngine;
using CorePiece = Match3.Core.Piece;

namespace Code.Gameplay
{
    // One sprite on the board. It knows nothing about the rules and nothing about tweening: the
    // animator writes Home, input writes Nudge, and the transform is their sum.
    [DisallowMultipleComponent]
    public sealed class PieceView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;

        private Vector3 _home;
        private Vector3 _nudge;

        public int PieceId { get; private set; } = CorePiece.NoId;

        public CorePiece Piece { get; private set; }

        // Where the piece logically is. Arrival is measured against this, never against the
        // transform, so a piece the player is dragging still counts as sitting in its cell -
        // which is what lets the gate accept a swap on the piece under the finger.
        public Vector3 Home
        {
            get => _home;
            set
            {
                _home = value;
                Apply();
            }
        }

        // Pure presentation: how far the finger has pulled the sprite away from Home.
        public Vector3 Nudge
        {
            get => _nudge;
            set
            {
                _nudge = value;
                Apply();
            }
        }

        public Color Tint
        {
            get => _renderer.color;
            set => _renderer.color = value;
        }

        public int SortingOrder
        {
            get => _renderer.sortingOrder;
            set => _renderer.sortingOrder = value;
        }

        public Sprite Sprite
        {
            get => _renderer.sprite;
            set => _renderer.sprite = value;
        }

        public void Bind(int pieceId, CorePiece piece, Sprite sprite, Vector3 home, int sortingOrder)
        {
            PieceId = pieceId;
            Piece = piece;
            _renderer.sprite = sprite;
            _renderer.color = Color.white;
            _renderer.sortingOrder = sortingOrder;
            _nudge = Vector3.zero;
            _home = home;
            transform.localScale = Vector3.one;
            Apply();
        }

        // Re-keying rather than respawning: a TNT replaces a normal piece in place, so the same
        // sprite carries on under a new id.
        public void Rebind(int pieceId, CorePiece piece)
        {
            PieceId = pieceId;
            Piece = piece;
        }

        public void Release()
        {
            PieceId = CorePiece.NoId;
            Piece = CorePiece.Empty;
            _nudge = Vector3.zero;
            _renderer.color = Color.white;
            transform.localScale = Vector3.one;
        }

        public bool IsAt(Vector3 position, float tolerance) => (_home - position).sqrMagnitude <= tolerance * tolerance;

        public override string ToString() => $"piece {PieceId} {Piece}";

        private void Apply() => transform.localPosition = _home + _nudge;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<SpriteRenderer>();
            }
        }
#endif
    }
}
