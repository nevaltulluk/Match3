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

        private EventBus _bus;
        private Match3Game _game;

        // Selection is keyed by piece id, never by cell. Another chain's gravity can pull the
        // selected piece down a row between the two taps, and a cell-keyed selection would
        // cheerfully swap whatever landed there instead.
        private int _selectedId = Piece.NoId;

        private int _heldId = Piece.NoId;
        private Vector2 _pressPoint;
        private bool _dragFired;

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

            if (!_game.AcceptsInput)
            {
                // A shuffle, or any other state change, invalidates a gesture in progress.
                Cancel();
                return;
            }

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
            if (!TryCellOf(_heldId, out GridPos from))
            {
                Cancel();
                return;
            }

            _dragFired = true;
            ClearFollow(_heldId);
            ClearSelection();
            Request(from, Neighbour(from, travel));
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
                    _bus.Fire(new DetonateRequested(tapped));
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

            GridPos from = selectedCell;
            ClearSelection();
            Request(from, tapped);
        }

        // A command with no return value, so the bus is the right channel: the same SwapRequested
        // can come from a tap-tap, a drag, or a test. Hit-testing cannot go on the bus - it has
        // to answer this frame with a piece id, and EventBus is fire-and-forget.
        private void Request(GridPos from, GridPos to) => _bus.Fire(new SwapRequested(from, to));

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

        private void Cancel()
        {
            ClearFollow(_heldId);
            _heldId = Piece.NoId;
            _dragFired = false;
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
