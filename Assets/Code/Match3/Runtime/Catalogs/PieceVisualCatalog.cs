using System;
using System.Collections.Generic;
using Match3.Core;
using UnityEngine;

namespace Code.Gameplay
{
    // Deliberately a ScriptableObject rather than another section of GameConfig.json: JSON holds
    // numeric tunables, ScriptableObjects hold asset references. JsonUtility cannot round-trip a
    // Sprite, and pushing paths through the config would trade a compile-time reference for a
    // runtime lookup that fails silently.
    [CreateAssetMenu(menuName = "Match3/Piece Visual Catalog", fileName = "PieceVisualCatalog")]
    public sealed class PieceVisualCatalog : ScriptableObject
    {
        [Serializable]
        public struct ColorVisuals
        {
            [Tooltip("Board colour index. ColorPicker hands out 1..ColorCount; 0 means empty.")]
            public int Color;

            public Sprite Sprite;

            [Tooltip("Debris burst played where the piece died. Root system; children play with it.")]
            public ParticleSystem PopFx;
        }

        [SerializeField] private ColorVisuals[] _normal = Array.Empty<ColorVisuals>();
        [SerializeField] private Sprite _tnt;
        [SerializeField] private ParticleSystem _tntPopFx;

        private readonly Dictionary<int, Sprite> _byColor = new Dictionary<int, Sprite>();
        private readonly Dictionary<int, ParticleSystem> _fxByColor = new Dictionary<int, ParticleSystem>();
        private bool _indexed;

        public Sprite Tnt => _tnt;

        public ParticleSystem TntPopFx => _tntPopFx;

        public int ColorCount => _normal.Length;

        public Sprite Resolve(Piece piece)
        {
            if (piece.Type == PieceType.Tnt)
            {
                return _tnt;
            }

            return ForColor(piece.Color);
        }

        public Sprite ForColor(int color)
        {
            if (!_indexed)
            {
                Index();
            }

            return _byColor.TryGetValue(color, out Sprite sprite) ? sprite : null;
        }

        // Unlike the sprites, a missing burst is not worth refusing to start over: the board still
        // reads correctly without it, so callers treat null as "this colour has no burst".
        public ParticleSystem ResolvePopFx(Piece piece)
        {
            if (piece.Type == PieceType.Tnt)
            {
                return _tntPopFx;
            }

            return PopFxForColor(piece.Color);
        }

        public ParticleSystem PopFxForColor(int color)
        {
            if (!_indexed)
            {
                Index();
            }

            return _fxByColor.TryGetValue(color, out ParticleSystem fx) ? fx : null;
        }

        // Fails loudly at startup instead of drawing an invisible board, which is otherwise very
        // easy to mistake for a broken reconciler.
        public bool Validate(int colorCount, out string problem)
        {
            if (!_indexed)
            {
                Index();
            }

            if (_tnt == null)
            {
                problem = "no TNT sprite assigned";
                return false;
            }

            for (int color = 1; color <= colorCount; color++)
            {
                if (!_byColor.TryGetValue(color, out Sprite sprite) || sprite == null)
                {
                    problem = $"no sprite for colour {color} (config asks for {colorCount} colours)";
                    return false;
                }
            }

            problem = null;
            return true;
        }

        private void OnEnable() => _indexed = false;

        private void OnValidate() => _indexed = false;

        private void Index()
        {
            _byColor.Clear();
            _fxByColor.Clear();

            for (int i = 0; i < _normal.Length; i++)
            {
                _byColor[_normal[i].Color] = _normal[i].Sprite;
                _fxByColor[_normal[i].Color] = _normal[i].PopFx;
            }

            _indexed = true;
        }
    }
}
