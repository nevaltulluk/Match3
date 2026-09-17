using Code.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Code.Editor
{
    // Edit-mode grid of tiles and pieces so Cell Size / Tile Fill can be judged in the Scene view
    // without entering Play. Runtime Build still owns the live board; this preview is thrown away
    // on play and never written into a build.
    [CustomEditor(typeof(BoardView))]
    public sealed class BoardViewEditor : UnityEditor.Editor
    {
        public const string PreviewRootName = "__EditorBoardPreview";

        private const string WidthKey = "Match3.BoardPreview.Width";
        private const string HeightKey = "Match3.BoardPreview.Height";

        [InitializeOnLoadMethod]
        private static void ClearPreviewBeforePlay()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.ExitingEditMode)
                {
                    return;
                }

                BoardView[] views = Object.FindObjectsByType<BoardView>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

                for (int i = 0; i < views.Length; i++)
                {
                    ClearPreview(views[i]);
                }
            };
        }

        public override void OnInspectorGUI()
        {
            float cellSize = serializedObject.FindProperty("_cellSize").floatValue;
            float tileFill = serializedObject.FindProperty("_tileFill").floatValue;

            DrawDefaultInspector();
            serializedObject.Update();

            bool sizeChanged = !Mathf.Approximately(serializedObject.FindProperty("_cellSize").floatValue, cellSize)
                || !Mathf.Approximately(serializedObject.FindProperty("_tileFill").floatValue, tileFill);

            BoardView view = (BoardView)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Editor Board Preview", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Places tiles under a dummy piece grid so you can read Cell Size and Tile Fill in the Scene view. Does nothing at runtime.",
                MessageType.Info);

            int storedWidth = EditorPrefs.GetInt(WidthKey, 8);
            int storedHeight = EditorPrefs.GetInt(HeightKey, 8);
            int width = Mathf.Max(1, EditorGUILayout.IntField("Columns", storedWidth));
            int height = Mathf.Max(1, EditorGUILayout.IntField("Rows", storedHeight));
            EditorPrefs.SetInt(WidthKey, width);
            EditorPrefs.SetInt(HeightKey, height);

            EditorGUILayout.LabelField("Tile world size", (view.CellSize * view.TileFill).ToString("0.###"));

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUILayout.BeginHorizontal();

                if (GUILayout.Button("Lay Out Board"))
                {
                    LayOut(view, width, height);
                }

                if (GUILayout.Button("Clear"))
                {
                    ClearPreview(view);
                }

                EditorGUILayout.EndHorizontal();
            }

            bool gridChanged = width != storedWidth || height != storedHeight;
            if ((sizeChanged || gridChanged) && !Application.isPlaying && FindPreviewRoot(view) != null)
            {
                LayOut(view, width, height);
            }
        }

        public static void ClearPreview(BoardView view)
        {
            Transform root = FindPreviewRoot(view);
            if (root != null)
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }

        private void LayOut(BoardView view, int width, int height)
        {
            serializedObject.Update();

            SpriteRenderer tilePrefab =
                serializedObject.FindProperty("_tilePrefab").objectReferenceValue as SpriteRenderer;
            PieceVisualCatalog catalog =
                serializedObject.FindProperty("_catalog").objectReferenceValue as PieceVisualCatalog;
            PiecePool pool = serializedObject.FindProperty("_pool").objectReferenceValue as PiecePool;

            if (tilePrefab == null)
            {
                Debug.LogWarning($"[{nameof(BoardViewEditor)}] Assign a Tile Prefab on {view.name} first.", view);
                return;
            }

            ClearPreview(view);

            Transform parent = view.BoardRoot;
            GameObject root = new GameObject(PreviewRootName);
            root.hideFlags = HideFlags.DontSave;
            root.transform.SetParent(parent, false);

            Transform tileParent = CreateFolder(root.transform, "Tiles");
            Transform pieceParent = CreateFolder(root.transform, "Pieces");

            PieceView piecePrefab = FindPiecePrefab(pool);
            int colorCount = catalog != null ? catalog.ColorCount : 0;
            int color = 1;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector3 local = view.WorldOf(x, y, width, height);

                    SpriteRenderer tile = Object.Instantiate(tilePrefab, tileParent);
                    tile.name = $"Tile_{x}_{y}";
                    tile.gameObject.hideFlags = HideFlags.DontSave;
                    Transform tileXf = tile.transform;
                    tileXf.localPosition = local;
                    tileXf.localRotation = Quaternion.identity;
                    tileXf.localScale = Vector3.one;
                    tile.color = view.TileTintAt(x, y);
                    view.SizeTile(tile);

                    if (piecePrefab == null)
                    {
                        continue;
                    }

                    PieceView piece = Object.Instantiate(piecePrefab, pieceParent);
                    piece.name = $"Piece_{x}_{y}";
                    piece.gameObject.hideFlags = HideFlags.DontSave;
                    piece.gameObject.SetActive(true);
                    piece.transform.localPosition = local;
                    piece.transform.localRotation = Quaternion.identity;
                    piece.SortingOrder = height - y;

                    if (colorCount > 0)
                    {
                        Sprite sprite = catalog.ForColor(color);
                        if (sprite != null)
                        {
                            piece.Sprite = sprite;
                        }

                        color++;
                        if (color > colorCount)
                        {
                            color = 1;
                        }
                    }
                }
            }
        }

        private static Transform CreateFolder(Transform parent, string name)
        {
            GameObject folder = new GameObject(name);
            folder.hideFlags = HideFlags.DontSave;
            Transform xf = folder.transform;
            xf.SetParent(parent, false);
            return xf;
        }

        private static PieceView FindPiecePrefab(PiecePool pool)
        {
            if (pool == null)
            {
                return null;
            }

            SerializedObject poolObject = new SerializedObject(pool);
            return poolObject.FindProperty("_prefab").objectReferenceValue as PieceView;
        }

        private static Transform FindPreviewRoot(BoardView view)
        {
            if (view == null)
            {
                return null;
            }

            Transform parent = view.BoardRoot;
            Transform existing = parent.Find(PreviewRootName);
            return existing;
        }
    }
}
