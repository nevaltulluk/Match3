using System.Collections.Generic;
using System.IO;
using Coffee.UIExtensions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Code.Editor
{
    // World ParticleSystems parented under a Screen Space Overlay canvas never draw.
    // Wrap the Hyper Casual FX confetti prefabs with Coffee.UIParticle so they render as UI.
    public static class ConvertConfettiToUiParticle
    {
        private const string OutputDir = "Assets/Prefabs/LevelEnd";
        private const string InitScenePath = "Assets/Scenes/InitScene.unity";
        private const string PopupName = "LevelEndSuccessPopup";
        private const float UiScale = 100f;
        private const float CustomViewSize = 40f;

        private static readonly ConfettiEntry[] Entries =
        {
            new ConfettiEntry(
                "Assets/Art/Hyper Casual FX/Prefabs/Confetti/Confetti_blast_multicolor.prefab",
                $"{OutputDir}/Confetti_blast_multicolor_UI.prefab"),
            new ConfettiEntry(
                "Assets/Art/Hyper Casual FX/Prefabs/Confetti/Confetti_directional_multicolor.prefab",
                $"{OutputDir}/Confetti_directional_multicolor_UI.prefab")
        };

        [MenuItem("Match3/Convert Confetti To UI Particle")]
        public static void Run()
        {
            Directory.CreateDirectory(OutputDir.Replace("Assets/", Application.dataPath + "/"));

            foreach (ConfettiEntry entry in Entries)
            {
                Wrap(entry);
            }

            PatchInitScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ConvertConfettiToUiParticle] wrapped blast and directional as UI particles.");
        }

        private static void Wrap(ConfettiEntry entry)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(entry.SourcePath);
            if (source == null)
            {
                Debug.LogError($"[ConvertConfettiToUiParticle] missing {entry.SourcePath}");
                return;
            }

            string uiName = Path.GetFileNameWithoutExtension(entry.UiPath) ?? "Confetti_UI";
            GameObject wrapper = new GameObject(uiName, typeof(RectTransform), typeof(CanvasRenderer), typeof(UIParticle));
            wrapper.layer = 5;

            RectTransform rect = wrapper.GetComponent<RectTransform>();
            Stretch(rect);

            UIParticle ui = wrapper.GetComponent<UIParticle>();
            ui.scale = UiScale;
            ui.useCustomView = true;
            ui.customViewSize = CustomViewSize;
            ui.autoScalingMode = UIParticle.AutoScalingMode.Transform;
            ui.positionMode = UIParticle.PositionMode.Relative;
            ui.raycastTarget = false;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.layer = 5;
            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = 5;
            }

            ui.SetParticleSystemInstance(instance, false);

            foreach (ParticleSystem system in wrapper.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }

            PrefabUtility.SaveAsPrefabAsset(wrapper, entry.UiPath);
            Object.DestroyImmediate(wrapper);
            Debug.Log($"[ConvertConfettiToUiParticle] wrote {entry.UiPath}");
        }

        private static void PatchInitScene()
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(InitScenePath, OpenSceneMode.Single);
            GameObject popup = FindInScene(PopupName);
            if (popup == null)
            {
                Debug.LogError($"[ConvertConfettiToUiParticle] {PopupName} not found in {InitScenePath}");
                return;
            }

            Canvas canvas = popup.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                    | AdditionalCanvasShaderChannels.Normal
                    | AdditionalCanvasShaderChannels.Tangent;
            }

            List<GameObject> stale = new List<GameObject>();
            foreach (Transform child in popup.transform)
            {
                if (child.name.StartsWith("Confetti_"))
                {
                    stale.Add(child.gameObject);
                }
            }

            foreach (GameObject go in stale)
            {
                Object.DestroyImmediate(go);
            }

            foreach (ConfettiEntry entry in Entries)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.UiPath);
                if (prefab == null)
                {
                    Debug.LogError($"[ConvertConfettiToUiParticle] missing {entry.UiPath}");
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, popup.transform);
                instance.name = prefab.name;
                Stretch(instance.GetComponent<RectTransform>());
                instance.transform.SetAsLastSibling();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject FindInScene(string name)
        {
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                Transform found = FindRecursive(root.transform, name);
                if (found != null)
                {
                    return found.gameObject;
                }
            }

            return null;
        }

        private static Transform FindRecursive(Transform current, string name)
        {
            if (current.name == name)
            {
                return current;
            }

            foreach (Transform child in current)
            {
                Transform found = FindRecursive(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        private readonly struct ConfettiEntry
        {
            public readonly string SourcePath;
            public readonly string UiPath;

            public ConfettiEntry(string sourcePath, string uiPath)
            {
                SourcePath = sourcePath;
                UiPath = uiPath;
            }
        }
    }
}
