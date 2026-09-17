using System.IO;
using Code.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Code.Editor
{
    /// <summary>
    /// Builds the gameplay HUD and drops the three end screens into GameScene, wiring every
    /// serialized reference. Run once from Tools/Match3; it replaces whatever it built last time, so
    /// re-running after a layout change is safe.
    /// </summary>
    /// <remarks>
    /// This exists because hand-authoring scene YAML for a UI hierarchy is how you get a scene that
    /// looks right and is wired wrong. The tool is disposable - once the scene is committed it can go.
    /// </remarks>
    public static class GameSceneBuilder
    {
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string FontPath = "Assets/Art/Fonts/Chiron_GoRound_TC/ChironGoRoundTC-ExtraBold SDF.asset";
        private const string ComboLabelPath = "Assets/Prefabs/Hud/ComboLabel.prefab";
        private const string FadePath = "Assets/Prefabs/LevelEnd/Fade.prefab";
        private const string SuccessPopupPath = "Assets/Prefabs/LevelEnd/LevelEndSuccessPopup.prefab";
        private const string SuccessPopupBPath = "Assets/Prefabs/LevelEnd/LevelEndSuccessPopupB.prefab";
        private const string FailPopupPath = "Assets/Prefabs/LevelEnd/LevelEndFailPopup.prefab";

        private const string HudName = "GameHud";
        private const string LevelEndName = "LevelEnd";

        private static readonly Color Ink = new Color(1f, 0.98f, 0.9f, 1f);
        private static readonly Color BarTrack = new Color(0f, 0f, 0f, 0.35f);
        private static readonly Color BarFill = new Color(0.45f, 0.82f, 0.3f, 1f);

        // Public so it can be driven headlessly with -executeMethod as well as from the menu.
        [MenuItem("Tools/Match3/Build Game HUD and End Screens")]
        public static void Build()
        {
            if (!TryOpenGameScene())
            {
                return;
            }

            Canvas canvas = FindCanvas();

            if (canvas == null)
            {
                Debug.LogError($"[{nameof(GameSceneBuilder)}] No Canvas in GameScene. Add one and run again.");
                return;
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

            if (font == null)
            {
                Debug.LogWarning($"[{nameof(GameSceneBuilder)}] Font missing at {FontPath}; TMP defaults will be used.");
            }

            Replace(canvas.transform, HudName);
            Replace(canvas.transform, LevelEndName);

            BuildHud(canvas, font);
            BuildLevelEnd(canvas);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log($"[{nameof(GameSceneBuilder)}] GameScene wired: HUD, combo popup, cascade banner and the three end screens.");
        }

        private static bool TryOpenGameScene()
        {
            if (SceneManager.GetActiveScene().path == GameScenePath)
            {
                return true;
            }

            // Headless there is nobody to ask, and the scene the batch started on is an empty
            // untitled one anyway.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }

            EditorSceneManager.OpenScene(GameScenePath);
            return true;
        }

        private static Canvas FindCanvas()
        {
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);

            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].isRootCanvas)
                {
                    return canvases[i];
                }
            }

            return null;
        }

        // Idempotence: the tool owns these two subtrees, so a rebuild starts from nothing rather than
        // stacking a second HUD on top of the first.
        private static void Replace(Transform parent, string name)
        {
            Transform existing = parent.Find(name);

            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }
        }

        private static void BuildHud(Canvas canvas, TMP_FontAsset font)
        {
            RectTransform hud = CreateRect(HudName, canvas.transform, stretch: true);
            GameHud hudComponent = hud.gameObject.AddComponent<GameHud>();

            // Top bar. The board is centred, so everything the player reads while playing sits above
            // it and nothing overlaps the grid.
            RectTransform top = CreateRect("TopBar", hud, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 420f));
            top.offsetMin = new Vector2(48f, top.offsetMin.y);
            top.offsetMax = new Vector2(-48f, top.offsetMax.y);

            TextMeshProUGUI levelText = CreateText("LevelLabel", top, font, 52f, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -24f), new Vector2(520f, 72f), "LEVEL 1");

            TextMeshProUGUI scoreText = CreateText("ScoreValue", top, font, 118f, TextAlignmentOptions.Top,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(760f, 150f), "0");

            RectTransform track = CreateImage("GoalTrack", top, BarTrack,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -268f), new Vector2(560f, 34f));

            Image fill = CreateImage("GoalFill", track, BarFill, stretch: true).GetComponent<Image>();
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;

            TextMeshProUGUI goalText = CreateText("GoalLabel", top, font, 42f, TextAlignmentOptions.Top,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(560f, 60f), "GOAL");

            // The clock and the move counter share a slot: GameStarted activates one of them.
            RectTransform timerRoot = CreateRect("Timer", top, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(360f, 96f));
            TimerView timer = timerRoot.gameObject.AddComponent<TimerView>();
            TextMeshProUGUI timeText = CreateText("TimeValue", timerRoot, font, 66f, TextAlignmentOptions.TopRight, stretch: true, text: "00:00");

            RectTransform movesRoot = CreateRect("Moves", top, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(360f, 96f));
            MovesView moves = movesRoot.gameObject.AddComponent<MovesView>();
            TextMeshProUGUI movesText = CreateText("MovesValue", movesRoot, font, 66f, TextAlignmentOptions.TopRight, stretch: true, text: "0");
            CreateText("MovesCaption", movesRoot, font, 34f, TextAlignmentOptions.BottomRight,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, -34f), new Vector2(360f, 44f), "MOVES");

            // Combo labels sit above the board and below the end screens, which is what a plain child
            // ordering gives: this layer is inside the HUD, the popups come after it.
            RectTransform comboLayer = CreateRect("ComboLayer", hud, stretch: true);
            ComboPopup combo = comboLayer.gameObject.AddComponent<ComboPopup>();

            // The cascade verdict comes after the combo layer, so it crosses in front of the floating
            // labels rather than through them. Centred: it lands over the middle of the board.
            RectTransform bannerLayer = CreateRect("ComboBanner", hud, stretch: true);
            ComboBanner banner = bannerLayer.gameObject.AddComponent<ComboBanner>();

            RectTransform bannerLine = CreateRect("BannerLine", bannerLayer,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 220f));

            TextMeshProUGUI bannerText = AddText(bannerLine, font, 96f, TextAlignmentOptions.Center, "Amazing x4");
            bannerText.textWrappingMode = TextWrappingModes.NoWrap;
            bannerLine.gameObject.SetActive(false);

            Wire(banner,
                ("_root", bannerLine),
                ("_label", bannerText));

            Wire(timer, ("_timeText", timeText));
            Wire(moves, ("_movesText", movesText));

            ScoreView score = CreateScoreView(hud, scoreText, goalText, fill);

            Wire(combo,
                ("_root", comboLayer),
                ("_labelPrefab", LoadOrCreateComboLabel(font)),
                ("_worldCamera", Object.FindAnyObjectByType<Camera>()));

            Wire(hudComponent,
                ("_levelText", levelText),
                ("_score", score),
                ("_timer", timer),
                ("_moves", moves),
                ("_combo", combo),
                ("_banner", banner));
        }

        // ScoreView lives on the HUD root rather than on the number it writes: it owns a group of
        // widgets, not one of them.
        private static ScoreView CreateScoreView(RectTransform hud, TMP_Text scoreText, TMP_Text goalText, Image fill)
        {
            ScoreView score = hud.gameObject.AddComponent<ScoreView>();

            Wire(score,
                ("_scoreText", scoreText),
                ("_goalText", goalText),
                ("_goalFill", fill));

            return score;
        }

        private static void BuildLevelEnd(Canvas canvas)
        {
            RectTransform root = CreateRect(LevelEndName, canvas.transform, stretch: true);
            LevelEndController controller = root.gameObject.AddComponent<LevelEndController>();

            // First, so every screen placed after it draws in front of the dim.
            GameObject fade = Place(FadePath, root);

            LevelEndSuccessPopupView variantA = Place<LevelEndSuccessPopupView>(SuccessPopupPath, root);
            LevelEndSuccessPopupView variantB = Place<LevelEndSuccessPopupView>(SuccessPopupBPath, root);
            LevelEndFailPopupView fail = Place<LevelEndFailPopupView>(FailPopupPath, root);

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("_fade").objectReferenceValue = fade == null ? null : fade.GetComponent<RectTransform>();
            SerializedProperty variants = so.FindProperty("_successVariants");
            variants.arraySize = 2;
            variants.GetArrayElementAtIndex(0).objectReferenceValue = variantA;
            variants.GetArrayElementAtIndex(1).objectReferenceValue = variantB;
            so.FindProperty("_failPopup").objectReferenceValue = fail;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Instances rather than prefabs to instantiate at runtime: every screen is then reachable in
        // the editor without entering play, and nothing allocates when the round ends.
        private static T Place<T>(string prefabPath, Transform parent) where T : Component
        {
            GameObject instance = Place(prefabPath, parent);

            if (instance == null)
            {
                return null;
            }

            T view = instance.GetComponent<T>();

            if (view == null)
            {
                Debug.LogError($"[{nameof(GameSceneBuilder)}] {instance.name} has no {typeof(T).Name}.");
            }

            return view;
        }

        private static GameObject Place(string prefabPath, Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab == null)
            {
                Debug.LogError($"[{nameof(GameSceneBuilder)}] Prefab missing at {prefabPath}.");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            RectTransform rect = instance.GetComponent<RectTransform>();

            if (rect != null)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            instance.SetActive(false);

            return instance;
        }

        private static TMP_Text LoadOrCreateComboLabel(TMP_FontAsset font)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(ComboLabelPath);

            if (existing != null)
            {
                return existing.GetComponent<TMP_Text>();
            }

            string directory = Path.GetDirectoryName(ComboLabelPath);

            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                AssetDatabase.Refresh();
            }

            GameObject temp = new GameObject("ComboLabel", typeof(RectTransform));
            TextMeshProUGUI text = temp.AddComponent<TextMeshProUGUI>();
            Style(text, font, 44f, TextAlignmentOptions.Center);

            // "+480 x5" at the deepest tier's font size is wider than the label: wrapped, it would
            // break the multiplier onto its own line halfway through a cascade.
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = "+0";
            ((RectTransform)temp.transform).sizeDelta = new Vector2(280f, 90f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, ComboLabelPath);
            Object.DestroyImmediate(temp);

            return saved.GetComponent<TMP_Text>();
        }

        private static RectTransform CreateRect(string name, Transform parent, bool stretch)
        {
            return stretch
                ? CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero)
                : CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));
        }

        private static RectTransform CreateRect(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;

            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            rect.localScale = Vector3.one;

            return rect;
        }

        private static RectTransform CreateImage(string name, Transform parent, Color color, bool stretch)
        {
            RectTransform rect = CreateRect(name, parent, stretch);
            AddImage(rect, color);
            return rect;
        }

        private static RectTransform CreateImage(
            string name,
            Transform parent,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);
            AddImage(rect, color);
            return rect;
        }

        private static void AddImage(RectTransform rect, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
        }

        private static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            float fontSize,
            TextAlignmentOptions alignment,
            bool stretch,
            string text)
        {
            RectTransform rect = CreateRect(name, parent, stretch);
            return AddText(rect, font, fontSize, alignment, text);
        }

        private static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            float fontSize,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            string text)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);
            return AddText(rect, font, fontSize, alignment, text);
        }

        private static TextMeshProUGUI AddText(RectTransform rect, TMP_FontAsset font, float fontSize, TextAlignmentOptions alignment, string text)
        {
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            Style(label, font, fontSize, alignment);
            label.text = text;
            return label;
        }

        private static void Style(TMP_Text label, TMP_FontAsset font, float fontSize, TextAlignmentOptions alignment)
        {
            if (font != null)
            {
                label.font = font;
            }

            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = Ink;
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Overflow;
        }

        private static void Wire(Component target, params (string Field, Object Value)[] references)
        {
            SerializedObject so = new SerializedObject(target);

            for (int i = 0; i < references.Length; i++)
            {
                SerializedProperty property = so.FindProperty(references[i].Field);

                if (property == null)
                {
                    Debug.LogError($"[{nameof(GameSceneBuilder)}] {target.GetType().Name} has no field {references[i].Field}.");
                    continue;
                }

                property.objectReferenceValue = references[i].Value;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
