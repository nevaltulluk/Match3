using Code.Containers;
using Code.Events;
using Match3.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Code.Gameplay
{
    // Both required gestures over one pointer, plus the second tap on a TNT that lights it where it
    // stands. Everything resolves cell-first - screen point to grid
    // coordinates to board[cell] - and is then validated by piece id. Sprite hit-testing would be
    // wrong here: a falling sprite sits between cells and answers with a piece the gate cannot
    // confirm, which is precisely the desync the id compare exists to catch.
    public sealed class BoardInput : MonoBehaviour
    {
        [SerializeField] private Camera _camera;

        [Tooltip("Fraction of a cell the finger must travel before a press counts as a drag.")]
        [SerializeField] private float _dragThreshold = 0.35f;

        [Tooltip("How far the held sprite is allowed to follow the finger, in cells.")]
        [SerializeField] private float _followDistance = 0.45f;

        [SerializeField] private Color _selectedTint = new Color(0.75f, 0.75f, 0.75f, 1f);

        [Tooltip("How long a completed gesture is held while the board refuses it. Long enough that " +
                 "a swipe made a few frames early still fires, short enough not to act on a stale one.")]
        [SerializeField] private float _bufferSeconds = 0.18f;

        private enum Buffered
        {
            None = 0,
            Swap = 1,
            Drag = 2,
            Detonate = 3
        }

        private EventBus _bus;
        private Match3Game _game;

        // Selection is keyed by piece id, never by cell. Another chain's gravity can pull the
        // selected piece down a row between the two taps, and a cell-keyed selection would
        // cheerfully swap whatever landed there instead.
        private int _selectedId = Piece.NoId;

        private int _heldId = Piece.NoId;
        private Vector2 _pressPoint;
        private bool _dragFired;

        // The pending gesture, held by piece id for the same reason selection is: cells go stale the
        // moment gravity moves a piece, and the whole point of the buffer is to survive exactly that.
        private Buffered _buffered;
        private int _bufferedFromId;
        private int _bufferedToId;
        private Vector2 _bufferedTravel;
        private float _bufferedUntil;

        private void Start()
        {
            if (MainContainer.Instance == null || GameContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(BoardInput)}] No container. Enter play from InitScene.");
                return;
            }

            _bus = MainContainer.Instance.Resolve<EventBus>();
            _game = GameContainer.Instance.Resolve<Match3Game>();

            if (_camera == null)
            {
                _camera = Camera.main;
            }
        }

        private void Update()
        {
            if (_game == null || !_game.IsReady)
            {
                return;
            }

            // Genuine invalidation only: the round is over, or the board is not on screen to be
            // touched. This used to fire on every frame the game was not Idle, which wiped the
            // gesture in progress sixty times a second through every cascade.
            if (!_game.AcceptsInput)
            {
                Cancel();
                return;
            }

            // Before the pointer, so a gesture that was a few frames early goes in the moment the
            // cells it names settle, ahead of anything the player is doing now.
            TryReplayBuffer();

            if (!TryReadPointer(out Vector2 screen, out bool pressedThisFrame, out bool held, out bool releasedThisFrame))
            {
                return;
            }

            // Not an else-if chain: a tap short enough to press and release inside one frame still
            // has to register.
            if (pressedThisFrame)
            {
                OnPress(screen);
            }

            if (held)
            {
                OnHold(screen);
            }

            if (releasedThisFrame)
            {
                OnRelease(screen);
            }
        }

        private void OnPress(Vector2 screen)
        {
            _dragFired = false;
            _pressPoint = screen;
            _heldId = TryPieceAt(screen, out int pieceId, out GridPos _) ? pieceId : Piece.NoId;
        }

        private void OnHold(Vector2 screen)
        {
            if (_dragFired || _heldId == Piece.NoId)
            {
                return;
            }

            Vector2 travel = WorldPoint(screen) - WorldPoint(_pressPoint);
            float cells = travel.magnitude / _game.CellSize;

            if (cells < _dragThreshold)
            {
                Follow(_heldId, travel);
                return;
            }

            // Gravity from another chain can claim the held piece mid-drag. The rule is to let it
            // fire: the sprite snaps down to its new cell and the gesture continues from there,
            // which is far less surprising than a drag that silently does nothing.
            if (!TryCellOf(_heldId, out GridPos _))
            {
                Cancel();
                return;
            }

            int draggedId = _heldId;
            _dragFired = true;
            ClearFollow(_heldId);

            // Dropped before the move may have fired. Leaving a piece highlighted for a swap that is
            // still only buffered - and may yet expire - shows the player a selection they do not have.
            ClearSelection();
            RequestDrag(draggedId, travel);
        }

        private void OnRelease(Vector2 screen)
        {
            ClearFollow(_heldId);
            _heldId = Piece.NoId;

            if (_dragFired)
            {
                _dragFired = false;
                return;
            }

            if (!TryPieceAt(screen, out int tappedId, out GridPos tapped))
            {
                ClearSelection();
                return;
            }

            if (_selectedId == Piece.NoId || _selectedId == tappedId)
            {
                // Tapping the same piece twice used to just re-select it. On a TNT that second tap
                // is the fuse: it reads as deliberate, it cannot be reached by a stray single tap,
                // and it spends a TNT the player has no neighbour to spare for.
                if (_selectedId == tappedId && _game.IsTntAt(tapped))
                {
                    ClearSelection();
                    RequestDetonate(tappedId);
                    return;
                }

                Select(tappedId);
                return;
            }

            // Re-validated on the second tap rather than trusted from the first: the selected piece
            // may have moved since, in which case its current cell is the one that counts.
            if (!TryCellOf(_selectedId, out GridPos selectedCell) || !Board.IsAdjacent(selectedCell, tapped))
            {
                Select(tappedId);
                return;
            }

            int fromId = _selectedId;
            ClearSelection();
            RequestSwap(fromId, tappedId);
        }

        // A command with no return value, so the bus is the right channel: the same SwapRequested
        // can come from a tap-tap, a drag, or a test. Hit-testing cannot go on the bus - it has
        // to answer this frame with a piece id, and EventBus is fire-and-forget.
        //
        // Every completed gesture goes through the buffer, including the ones the board can take
        // immediately: the replay attempt below fires those on the same frame, so there is one path
        // rather than a fast one and a slow one that can disagree.
        private void RequestSwap(int fromId, int toId)
        {
            Hold(Buffered.Swap, fromId, toId, Vector2.zero);
        }

        // A drag remembers its direction rather than its destination cell. The target is derived
        // from Neighbour(from, travel), and by replay time that cell may hold a different piece -
        // the direction is the part of the gesture that survives gravity.
        private void RequestDrag(int fromId, Vector2 travel)
        {
            Hold(Buffered.Drag, fromId, Piece.NoId, travel);
        }

        private void RequestDetonate(int pieceId)
        {
            Hold(Buffered.Detonate, pieceId, Piece.NoId, Vector2.zero);
        }

        private void Hold(Buffered kind, int fromId, int toId, Vector2 travel)
        {
            _buffered = kind;
            _bufferedFromId = fromId;
            _bufferedToId = toId;
            _bufferedTravel = travel;
            _bufferedUntil = Time.time + _bufferSeconds;

            TryReplayBuffer();
        }

        // Runs every frame until the gesture fires, expires, or stops being possible. Resolving ids
        // to cells each attempt is what lets a buffered move follow its pieces down the board.
        private void TryReplayBuffer()
        {
            if (_buffered == Buffered.None)
            {
                return;
            }

            if (Time.time > _bufferedUntil)
            {
                _buffered = Buffered.None;
                return;
            }

            switch (_buffered)
            {
                case Buffered.Swap:
                    ReplaySwap();
                    break;

                case Buffered.Drag:
                    ReplayDrag();
                    break;

                case Buffered.Detonate:
                    ReplayDetonate();
                    break;
            }
        }

        private void ReplaySwap()
        {
            // A piece that is gone was cleared by a cascade, so the move the player asked for no
            // longer exists. Same for a pair that is no longer neighbours.
            if (!TryCellOf(_bufferedFromId, out GridPos from) || !TryCellOf(_bufferedToId, out GridPos to))
            {
                _buffered = Buffered.None;
                return;
            }

            if (!Board.IsAdjacent(from, to))
            {
                _buffered = Buffered.None;
                return;
            }

            Fire(from, to);
        }

        private void ReplayDrag()
        {
            if (!TryCellOf(_bufferedFromId, out GridPos from))
            {
                _buffered = Buffered.None;
                return;
            }

            Fire(from, Neighbour(from, _bufferedTravel));
        }

        private void ReplayDetonate()
        {
            if (!TryCellOf(_bufferedFromId, out GridPos cell))
            {
                _buffered = Buffered.None;
                return;
            }

            if (!_game.CanDetonateNow(cell))
            {
                return;
            }

            _buffered = Buffered.None;
            _bus.Fire(new DetonateRequested(cell));
        }

        // Asked before firing rather than fired and hoped for: the bus is one-way, so this is the
        // only way to know whether to keep holding the gesture or let it go.
        private void Fire(GridPos from, GridPos to)
        {
            if (!_game.CanSwapNow(from, to))
            {
                return;
            }

            _buffered = Buffered.None;
            _bus.Fire(new SwapRequested(from, to));
        }

        private void Select(int pieceId)
        {
            ClearSelection();
            _selectedId = pieceId;
            _game.SetPieceTint(pieceId, _selectedTint);
        }

        private void ClearSelection()
        {
            if (_selectedId != Piece.NoId)
            {
                _game.SetPieceTint(_selectedId, Color.white);
            }

            _selectedId = Piece.NoId;
        }

        // Only for the cases where the gesture can no longer mean anything - the round ending, the
        // held piece being cleared out from under a drag. A board that is merely busy is not one of
        // them; that is what the buffer is for.
        private void Cancel()
        {
            ClearFollow(_heldId);
            _heldId = Piece.NoId;
            _dragFired = false;
            _buffered = Buffered.None;
            ClearSelection();
        }

        private void Follow(int pieceId, Vector2 travel)
        {
            float limit = _followDistance * _game.CellSize;
            _game.SetPieceNudge(pieceId, Vector3.ClampMagnitude(new Vector3(travel.x, travel.y, 0f), limit));
        }

        private void ClearFollow(int pieceId)
        {
            if (pieceId != Piece.NoId)
            {
                _game.SetPieceNudge(pieceId, Vector3.zero);
            }
        }

        // Cell first, then confirm the piece the view is showing there is the one the board holds.
        private bool TryPieceAt(Vector2 screen, out int pieceId, out GridPos cell)
        {
            pieceId = Piece.NoId;

            if (!_game.TryCellAt(WorldPoint(screen), out cell))
            {
                return false;
            }

            return _game.TrySettledPieceAt(cell, out pieceId);
        }

        private bool TryCellOf(int pieceId, out GridPos cell) => _game.TryCellOfPiece(pieceId, out cell);

        private static GridPos Neighbour(GridPos from, Vector2 travel)
        {
            if (Mathf.Abs(travel.x) >= Mathf.Abs(travel.y))
            {
                return new GridPos(from.X + (travel.x > 0f ? 1 : -1), from.Y);
            }

            return new GridPos(from.X, from.Y + (travel.y > 0f ? 1 : -1));
        }

        // Pointer.current is null on some Input System layouts even when a mouse is present.
        // The mouse is the same device the Game view actually feeds, so it is the fallback.
        private static bool TryReadPointer(out Vector2 screen, out bool pressedThisFrame, out bool held, out bool releasedThisFrame)
        {
            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                screen = pointer.position.ReadValue();
                pressedThisFrame = pointer.press.wasPressedThisFrame;
                held = pointer.press.isPressed;
                releasedThisFrame = pointer.press.wasReleasedThisFrame;
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                screen = mouse.position.ReadValue();
                pressedThisFrame = mouse.leftButton.wasPressedThisFrame;
                held = mouse.leftButton.isPressed;
                releasedThisFrame = mouse.leftButton.wasReleasedThisFrame;
                return true;
            }

            screen = default;
            pressedThisFrame = false;
            held = false;
            releasedThisFrame = false;
            return false;
        }

        private Vector3 WorldPoint(Vector2 screen)
        {
            // Depth is the camera's own distance to the board plane, so this is correct whether the
            // camera ends up orthographic or perspective.
            Vector3 point = _camera.ScreenToWorldPoint(
                new Vector3(screen.x, screen.y, -_camera.transform.position.z));

            point.z = 0f;
            return point;
        }
    }
}
