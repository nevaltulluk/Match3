using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Code.Editor
{
    /// <summary>
    /// A time scale dial docked beside the play controls in the main toolbar.
    /// </summary>
    [InitializeOnLoad]
    public static class TimeScaleToolbar
    {
        private const string ElementName = "Match3TimeScale";

        // Zero is deliberately in range - it is the one speed the play and pause buttons cannot
        // give you, and a frozen board stepped frame by frame is how a cascade gets read.
        private const float MinTimeScale = 0f;
        private const float MaxTimeScale = 4f;

        private static Slider _slider;

        static TimeScaleToolbar()
        {
            EditorApplication.update += TryInject;
            EditorApplication.playModeStateChanged += _ => SyncSlider();
        }

        private static void TryInject()
        {
            // Domain reload is off for play mode, so this has to survive the toolbar being
            // torn down and rebuilt without the static constructor running again.
            if (_slider != null && _slider.panel != null)
            {
                return;
            }

            VisualElement playModeZone = FindPlayModeZone();
            if (playModeZone == null || playModeZone.Q(ElementName) != null)
            {
                return;
            }

            playModeZone.Add(CreateElement());
        }

        private static VisualElement FindPlayModeZone()
        {
            System.Type toolbarType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Toolbar");
            if (toolbarType == null)
            {
                return null;
            }

            Object[] toolbars = Resources.FindObjectsOfTypeAll(toolbarType);
            if (toolbars.Length == 0)
            {
                return null;
            }

            FieldInfo rootField = toolbarType.GetField("m_Root", BindingFlags.NonPublic | BindingFlags.Instance);
            VisualElement root = rootField?.GetValue(toolbars[0]) as VisualElement;
            return root?.Q("ToolbarZonePlayMode");
        }

        private static VisualElement CreateElement()
        {
            VisualElement row = new VisualElement
            {
                name = ElementName,
                tooltip = "Time.timeScale for the whole game - the sim, the board tweens and the level timer all step off it"
            };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginLeft = 6;
            row.style.marginRight = 6;

            Label label = new Label("Time");
            label.style.marginRight = 4;
            label.style.fontSize = 11;

            // Seeded from the live value rather than from 1: entering play mode must not quietly
            // undo the speed that was dialled in.
            _slider = new Slider(MinTimeScale, MaxTimeScale)
            {
                value = Time.timeScale
            };
            _slider.style.width = 80;
            _slider.RegisterValueChangedCallback(evt => Time.timeScale = evt.newValue);

            row.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                evt.menu.AppendAction("Reset To 1x", _ => ResetTimeScale());
            }));

            row.Add(label);
            row.Add(_slider);
            return row;
        }

        // Time scale outlives play mode, so a round left running at 4x stays fast until something
        // puts it back. This is that something.
        private static void ResetTimeScale()
        {
            Time.timeScale = 1f;
            SyncSlider();
        }

        private static void SyncSlider()
        {
            if (_slider != null)
            {
                _slider.SetValueWithoutNotify(Time.timeScale);
            }
        }
    }
}
