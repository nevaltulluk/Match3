using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Code.Editor
{
    /// <summary>
    /// Quick access to the project scenes from the Unity menu bar.
    /// </summary>
    public static class SceneMenu
    {
        // Top-level menu. Priorities around 1100 place it between Window (1000) and Help (2000) in the menu bar.
        private const string MenuRoot = "Scenes/";

        [MenuItem(MenuRoot + "Init Scene %#1", priority = 1100)]
        private static void OpenInitScene() => OpenScene("Assets/Scenes/InitScene.unity");

        [MenuItem(MenuRoot + "Main Scene %#2", priority = 1101)]
        private static void OpenMainScene() => OpenScene("Assets/Scenes/MainScene.unity");

        [MenuItem(MenuRoot + "Game Scene %#3", priority = 1102)]
        private static void OpenGameScene() => OpenScene("Assets/Scenes/GameScene.unity");

        [MenuItem(MenuRoot + "Open Scene... %#o", priority = 1120)]
        private static void ShowSceneDropdown()
        {
            List<string> paths = FindScenePaths();
            if (paths.Count == 0)
            {
                Debug.LogWarning($"[{nameof(SceneMenu)}] No scenes found in the project.");
                return;
            }

            GUIContent[] options = new GUIContent[paths.Count];
            for (int i = 0; i < paths.Count; i++)
            {
                string folder = Path.GetFileName(Path.GetDirectoryName(paths[i]));
                options[i] = new GUIContent($"{Path.GetFileNameWithoutExtension(paths[i])} ({folder})");
            }

            EditorUtility.DisplayCustomMenu(DropdownAnchor(), options, -1, (userData, _, selected) => OpenScene(((List<string>)userData)[selected]), paths);
        }

        /// <summary>
        /// Menu commands run without a GUI event, so fall back to the focused window when the mouse position is unknown.
        /// </summary>
        private static Rect DropdownAnchor()
        {
            if (Event.current != null)
            {
                return new Rect(Event.current.mousePosition, Vector2.zero);
            }

            EditorWindow window = EditorWindow.focusedWindow;
            Vector2 anchor = window != null ? new Vector2(window.position.width * 0.5f, 0f) : Vector2.zero;
            return new Rect(anchor, Vector2.zero);
        }

        private static List<string> FindScenePaths()
        {
            string[] guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            List<string> paths = new List<string>(guids.Length);
            foreach (string guid in guids)
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            paths.Sort();
            return paths;
        }

        private static void OpenScene(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[{nameof(SceneMenu)}] Scene not found at {path}.");
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            }
        }
    }
}
