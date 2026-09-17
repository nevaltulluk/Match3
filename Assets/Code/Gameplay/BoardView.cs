using System;
using System.Collections.Generic;
using Match3.Core;
using Match3.Sim;
using UnityEngine;

namespace Code.Gameplay
{
  public sealed class BoardView : MonoBehaviour
    {
        // The plates are a hint under the pieces rather than a surface, so the checker is authored
        // at 25/255: visible on an empty cell, invisible under a piece.
        private const float TileAlpha = 25f / 255f;

        [SerializeField] private PiecePool _pool;
        [SerializeField] private BoardAnimator _animator;
        [SerializeField] private PieceVisualCatalog _catalog;
        [SerializeField] private PopFxPool _popFx;
        [SerializeField] private Transform _boardRoot;
        [SerializeField] private float _cellSize = 1f;

        [Tooltip("Every cosmetic number the board uses. Gameplay durations live in GameConfig.json.")]
        [SerializeField] private BoardFeel _feel = new BoardFeel();

        [Tooltip("How far above the board a refill starts, in cells. Must clear the board mask.")]
        [SerializeField] private int _spawnHeight = 2;

        [SerializeField] private int _baseSortingOrder = 0;

        [Tooltip("Static plate under every cell. Pieces fall and pop on top of these.")]
        [SerializeField] private SpriteRenderer _tilePrefab;

        [SerializeField] private Transform _tileRoot;

        [Tooltip("How much of the cell the plate covers. 1 fills it; a touch under 1 leaves a gap.")]
        [SerializeField] [Range(0.5f, 1.2f)] private float _tileFill = 0.95f;

        [Tooltip("Checkerboard plate colour for cells where column + row is even.")]
        [SerializeField] private Color _tileTintEven = new Color(0f, 0f, 1f, TileAlpha);

        [Tooltip("Checkerboard plate colour for cells where column + row is odd.")]
        [SerializeField] private Color _tileTintOdd = new Color(1f, 1f, 1f, TileAlpha);

        [Tooltip("Single plate behind the whole grid. Sized to columns x rows on Build.")]
        [SerializeField] private SpriteRenderer _tileBackground;

        [Tooltip("World units added on each side so the frame sits outside the pieces.")]
        [SerializeField] private float _tileBackgroundBorder = 0.3f;

        [Tooltip("Shaken when a TNT goes off. Left empty this is the main camera, and the board root if there is none.")]
        [SerializeField] private Transform _shakeTarget;

        private readonly Dictionary<int, PieceView> _views = new Dictionary<int, PieceView>();
        private readonly List<PieceView> _popping = new List<PieceView>();
        private readonly List<int> _arrived = new List<int>();
        private readonly List<SpriteRenderer> _tiles = new List<SpriteRenderer>();

        private Transform _shaken;
        private int _width;
        private int _height;
        private bool _popFxFailed;

        public bool IsReady { get; private set; }

        public PieceVisualCatalog Catalog => _catalog;

        public BoardAnimator Animator => _animator;

        public BoardFeel Feel => _feel;

        public Transform BoardRoot => _boardRoot != null ? _boardRoot : transform;

        public float CellSize => _cellSize;

        public float TileFill => _tileFill;

        public int ViewCount => _views.Count;

        public bool TryGetView(int pieceId, out PieceView view) => _views.TryGetValue(pieceId, out view);

        public bool HasAnimatingPieces
        {
            get
            {
                foreach (KeyValuePair<int, PieceView> entry in _views)
                {
                    if (_animator.IsAnimating(entry.Key))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public void Build(Board board, MatchSim sim)
        {
            Clear();

            _width = board.Width;
            _height = board.Height;

            // Both consumers of the feel are told about it before anything can animate or burst, and
            // both need the cell size, because every cosmetic distance in it is authored in cells.
            _animator.ApplyFeel(_feel, _cellSize);

            if (_popFx != null)
            {
                _popFx.Configure(_cellSize);
            }

            _shaken = ResolveShakeTarget();

            FitTileBackground();
            BuildTiles();

            _popFxFailed = false;

            try
            {
                PrewarmFx();
            }
            catch (Exception exception)
            {
                DisablePopFx(exception);
            }

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Piece piece = board[x, y];
                    if (piece.IsEmpty)
                    {
                        continue;
                    }

                    GridPos cell = new GridPos(x, y);
                    Adopt(piece.Id, piece, WorldOf(cell), cell);
                }
            }

            IsReady = true;
        }

        // The opening board is authored in place and then dropped in, so nothing is ever pending in
        // the sim during the intro - the Intro state is what holds input off, not the gate.
        public void PlayEntrance(float speed)
        {
            foreach (KeyValuePair<int, PieceView> entry in _views)
            {
                PieceView view = entry.Value;
                Vector3 home = view.Home;
                int row = Mathf.RoundToInt(home.y / _cellSize + (_height - 1) * 0.5f);
                _animator.Spawn(
                    view,
                    home + Vector3.up * ((_height + _spawnHeight) * _cellSize),
                    home,
                    speed,
                    row * _animator.EntranceStaggerSeconds);
            }
        }

        public void Clear()
        {
            _animator.KillAll();

            if (_popFx != null)
            {
                _popFx.StopAll();
            }

            foreach (KeyValuePair<int, PieceView> entry in _views)
            {
                _pool.Return(entry.Value);
            }

            _views.Clear();

            for (int i = 0; i < _popping.Count; i++)
            {
                _pool.Return(_popping[i]);
            }

            _popping.Clear();

            ClearTiles();
            IsReady = false;
        }

        // Everything the sim decided this frame, in order. Removals come before the adds that
        // reuse their cells, so a spawn never inherits a sprite that has not left yet.
        public void Consume(IReadOnlyList<PieceDelta> deltas, float speed)
        {
            for (int i = 0; i < deltas.Count; i++)
            {
                PieceDelta delta = deltas[i];

                switch (delta.Kind)
                {
                    case PieceDeltaKind.Added:
                        Spawn(delta, deltas, speed);
                        break;

                    case PieceDeltaKind.Moved:
                        Retarget(delta, deltas, speed);
                        break;

                    case PieceDeltaKind.Removed:
                        Pop(delta, speed);
                        break;

                    case PieceDeltaKind.Morphed:
                        Morph(delta, speed);
                        break;
                }
            }
        }

        // Arrival is polled, never signalled by OnComplete. Retargeting kills tweens constantly and
        // an interrupted tween can swallow or prematurely fire its own completion, so the honest
        // question is "is this sprite where the board says it goes, with nothing pulling on it".
        //
        // Deliberately IsMoving rather than IsAnimating: a landing squash still counts as an
        // animation, and while it counted as one here every cascade waited on a cosmetic wobble
        // before it would look for the next match.
        public void SyncArrivals(MatchSim sim)
        {
            _arrived.Clear();

            foreach (KeyValuePair<int, PieceView> entry in _views)
            {
                int pieceId = entry.Key;

                if (!sim.Pieces.IsPending(pieceId) || _animator.IsMoving(pieceId))
                {
                    continue;
                }

                if (sim.Pieces.TryGetTarget(pieceId, out GridPos target)
                    && entry.Value.IsAt(WorldOf(target), _cellSize * 0.01f))
                {
                    _arrived.Add(pieceId);
                }
            }

            for (int i = 0; i < _arrived.Count; i++)
            {
                sim.MarkArrived(_arrived[i]);
            }

            RecycleFinishedPops();
        }

        public Vector3 WorldOf(GridPos cell) => WorldOf(cell.X, cell.Y, _width, _height);

        public Vector3 WorldOf(int x, int y, int width, int height)
        {
            float px = (x - (width - 1) * 0.5f) * _cellSize;
            float py = (y - (height - 1) * 0.5f) * _cellSize;
            return new Vector3(px, py, 0f);
        }

        public void SizeTile(SpriteRenderer tile)
        {
            if (tile == null)
            {
                return;
            }

            FitTile(tile, _cellSize * _tileFill);
        }

        // Parity of the two indices, so the board reads as a checkerboard however it is sized.
        public Color TileTintAt(int x, int y) => ((x + y) & 1) == 0 ? _tileTintEven : _tileTintOdd;

        // Cell-first input resolution. Sprite hit-testing is wrong here: a falling sprite sits
        // between cells and would answer with a piece the gate cannot validate.
        public bool TryCellAt(Vector3 world, out GridPos cell)
        {
            Vector3 local = BoardRoot.InverseTransformPoint(world);

            int x = Mathf.RoundToInt(local.x / _cellSize + (_width - 1) * 0.5f);
            int y = Mathf.RoundToInt(local.y / _cellSize + (_height - 1) * 0.5f);

            cell = new GridPos(x, y);
            return x >= 0 && x < _width && y >= 0 && y < _height;
        }

        public Vector3 WorldCentreOf(GridPos cell) => BoardRoot.TransformPoint(WorldOf(cell));

        public Vector2 BoardSize => new Vector2(_width * _cellSize, _height * _cellSize);

        private void Spawn(PieceDelta delta, IReadOnlyList<PieceDelta> deltas, float speed)
        {
            PieceView view = Adopt(delta.Id, delta.Piece, WorldOf(delta.To) + Vector3.up * (_spawnHeight * _cellSize), delta.To);
            _animator.Fall(view, WorldOf(delta.To), speed, ColumnFallDelay(deltas, delta));
        }

        private void Retarget(PieceDelta delta, IReadOnlyList<PieceDelta> deltas, float speed)
        {
            if (!_views.TryGetValue(delta.Id, out PieceView view))
            {
                // The sim knows about a piece the view has never drawn; adopt it in place rather
                // than leaving a hole, and let the next arrival check settle it.
                view = Adopt(delta.Id, delta.Piece, WorldOf(delta.From), delta.To);
            }

            view.SortingOrder = SortingFor(delta.To);

            // Bottom of the falling stack starts immediately; each piece above waits a beat so
            // the column reads as a cascade instead of a single sliding block.
            if (delta.IsFall)
            {
                _animator.Fall(view, WorldOf(delta.To), speed, ColumnFallDelay(deltas, delta));
            }
            else
            {
                _animator.Swap(view, WorldOf(delta.To), speed);
            }
        }

        // Capped rank rather than raw rank: an eight-deep refill staggered all the way down trails
        // off long after the player has stopped caring which piece landed first.
        private float ColumnFallDelay(IReadOnlyList<PieceDelta> deltas, PieceDelta delta)
        {
            int rank = Mathf.Min(PiecesLandingBelow(deltas, delta), _animator.MaxStaggeredFalls);
            return _animator.FallStaggerSeconds * rank;
        }

        // Rank among this frame's column drops, landing cell bottom-first. Absolute row would
        // make a hole near the top wait for empty rows that are not moving.
        private static int PiecesLandingBelow(IReadOnlyList<PieceDelta> deltas, PieceDelta delta)
        {
            int below = 0;

            for (int i = 0; i < deltas.Count; i++)
            {
                PieceDelta other = deltas[i];
                if (!IsColumnDrop(other) || other.To.X != delta.To.X || other.To.Y >= delta.To.Y)
                {
                    continue;
                }

                below++;
            }

            return below;
        }

        private static bool IsColumnDrop(PieceDelta delta) =>
            delta.IsFall || delta.Kind == PieceDeltaKind.Added;

        private void Pop(PieceDelta delta, float speed)
        {
            if (!_views.TryGetValue(delta.Id, out PieceView view))
            {
                return;
            }

            _views.Remove(delta.Id);
            _animator.Kill(delta.Id);
            _animator.Pop(view, speed);
            _popping.Add(view);

            // A TNT going off is the one clear allowed a bigger burst and a nudge of the board. Its
            // own sprite is what the sim removes at the origin, so the detonation needs no separate
            // signal - the piece type is it.
            bool detonation = delta.Piece.Type == PieceType.Tnt;

            if (detonation)
            {
                _animator.Shake(_shaken);
            }

            // Fired at the cell the sim cleared rather than at the sprite: the debris belongs where
            // the board says the match happened, and it has to outlive the view, which is recycled
            // as soon as its pop tween ends.
            PlayFx(_catalog.ResolvePopFx(delta.Piece), delta.To, detonation ? _feel.SpecialPop : _feel.NormalPop);
        }

        private void PlayFx(ParticleSystem effect, GridPos cell, PopFxProfile profile)
        {
            if (_popFx == null || _popFxFailed || effect == null)
            {
                return;
            }

            try
            {
                _popFx.Play(effect, WorldCentreOf(cell), profile);
            }
            catch (Exception exception)
            {
                DisablePopFx(exception);
            }
        }

        // A broken effect reference throws on every single pop, so the first failure is reported in
        // full and the burst channel is switched off for the rest of the board. One exception in the
        // console beats several hundred identical ones burying whatever came after them. Build
        // clears the flag, so fixing the asset and restarting the round is enough to get FX back.
        private void DisablePopFx(Exception exception)
        {
            _popFxFailed = true;
            Debug.LogException(exception, this);
            Debug.LogError($"[{nameof(BoardView)}] Pop effects are off for this board after the exception above.", this);
        }

        private void Morph(PieceDelta delta, float speed)
        {
            Sprite sprite = _catalog.Resolve(delta.Piece);

            if (_views.TryGetValue(delta.ReplacedId, out PieceView view))
            {
                // Same sprite, new identity. Popping and respawning here would read as the match
                // eating the piece the reward is made of.
                _views.Remove(delta.ReplacedId);
                view.Rebind(delta.Id, delta.Piece);
                _views[delta.Id] = view;
            }
            else
            {
                view = Adopt(delta.Id, delta.Piece, WorldOf(delta.To), delta.To);
            }

            _animator.MorphToSpecial(view, sprite, speed);

            // One extra burst in the special's own cell, so being handed a TNT reads as louder than
            // the clear that produced it without needing a second effect asset. The TNT keeps the
            // colour of the group it came from, so the crumbs still match the pieces that died.
            PlayFx(_catalog.PopFxForColor(delta.Piece.Color), delta.To, _feel.NormalPop);
        }

        // Every burst the palette can ask for is built before the first pop, so a big cascade never
        // pays for an Instantiate mid-match.
        private void PrewarmFx()
        {
            if (_popFx == null)
            {
                return;
            }

            for (int color = 1; color <= _catalog.ColorCount; color++)
            {
                _popFx.Prewarm(_catalog.PopFxForColor(color), _feel.NormalPop);
            }

            _popFx.Prewarm(_catalog.TntPopFx, _feel.SpecialPop);
        }

        // The camera by default rather than the board: a detonation should move everything the player
        // is looking at, and the HUD sits on an overlay canvas, so shaking the camera leaves the score
        // and the clock still legible. Resolved once per Build - Camera.main is a tagged-object search.
        private Transform ResolveShakeTarget()
        {
            if (_shakeTarget != null)
            {
                return _shakeTarget;
            }

            Camera camera = Camera.main;
            return camera != null ? camera.transform : BoardRoot;
        }

        private PieceView Adopt(int pieceId, Piece piece, Vector3 home, GridPos cell)
        {
            PieceView view = _pool.Rent();
            view.transform.SetParent(BoardRoot, false);
            view.Bind(pieceId, piece, _catalog.Resolve(piece), home, SortingFor(cell));
            _views[pieceId] = view;
            return view;
        }

        private void RecycleFinishedPops()
        {
            for (int i = _popping.Count - 1; i >= 0; i--)
            {
                PieceView view = _popping[i];

                if (_animator.IsAnimating(view.PieceId))
                {
                    continue;
                }

                // Kill before returning, always. A recycled view with a live handle resurrects
                // somewhere it has no business being.
                _animator.Kill(view.PieceId);
                _popping.RemoveAt(i);
                _pool.Return(view);
            }
        }

        private int SortingFor(GridPos cell) => _baseSortingOrder + (_height - cell.Y);

        private void FitTileBackground()
        {
            if (_tileBackground == null)
            {
                return;
            }

            float border = Mathf.Max(0f, _tileBackgroundBorder) * 2f;
            Vector2 size = new Vector2(_width * _cellSize + border, _height * _cellSize + border);
            Transform xf = _tileBackground.transform;
            xf.localPosition = Vector3.zero;
            xf.localRotation = Quaternion.identity;

            // Sliced size is world units once scale is 1. Leaving the authored 4.32 x 6.64
            // scale in place would multiply the new size and overshoot the board.
            if (_tileBackground.drawMode != SpriteDrawMode.Simple)
            {
                xf.localScale = Vector3.one;
                _tileBackground.size = size;
                return;
            }

            Sprite sprite = _tileBackground.sprite;
            if (sprite == null)
            {
                return;
            }

            Vector2 bounds = sprite.bounds.size;
            if (bounds.x <= 0f || bounds.y <= 0f)
            {
                return;
            }

            xf.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        }

        // One plate per cell, laid down once per Build. They do not track pieces: a popped cell
        // still has a floor, which is the whole point of drawing them.
        private void BuildTiles()
        {
            ClearTiles();

            if (_tilePrefab == null)
            {
                return;
            }

            Transform parent = _tileRoot != null ? _tileRoot : BoardRoot;
            float size = _cellSize * _tileFill;

            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++)
                {
                    SpriteRenderer tile = Instantiate(_tilePrefab, parent);
                    Transform xf = tile.transform;
                    tile.name = $"Tile_{x}_{y}";
                    xf.localPosition = WorldOf(new GridPos(x, y));
                    xf.localRotation = Quaternion.identity;
                    xf.localScale = Vector3.one;
                    tile.color = TileTintAt(x, y);
                    FitTile(tile, size);
                    _tiles.Add(tile);
                }
            }
        }

        private static void FitTile(SpriteRenderer renderer, float size)
        {
            // The authored plates are sliced and slightly taller than wide. Writing size here
            // squares them to the cell so they sit flush under the pieces without overlapping.
            if (renderer.drawMode != SpriteDrawMode.Simple)
            {
                renderer.size = new Vector2(size, size);
                return;
            }

            Sprite sprite = renderer.sprite;
            if (sprite == null)
            {
                return;
            }

            Vector2 bounds = sprite.bounds.size;
            if (bounds.x <= 0f || bounds.y <= 0f)
            {
                return;
            }

            renderer.transform.localScale = new Vector3(size / bounds.x, size / bounds.y, 1f);
        }

        private void ClearTiles()
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                if (_tiles[i] != null)
                {
                    Destroy(_tiles[i].gameObject);
                }
            }

            _tiles.Clear();
        }

        private void OnDestroy() => _animator.KillAll();
    }
}
