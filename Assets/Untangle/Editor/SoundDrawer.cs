using Untangle.Game;
using UnityEditor;
using UnityEngine;

namespace Untangle.EditorTools
{
    /// Draws a Sound slot on one line: name | clip | volume slider | vary pitch.
    [CustomPropertyDrawer(typeof(Sound))]
    public class SoundDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect r, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(r, label, property);
            r = EditorGUI.PrefixLabel(r, GUIUtility.GetControlID(FocusType.Passive), label);
            int indent = EditorGUI.indentLevel; EditorGUI.indentLevel = 0;

            const float varyW = 52f, gap = 4f;
            float volW = Mathf.Clamp(r.width * 0.34f, 70f, 150f);
            float clipW = r.width - volW - varyW - gap * 2;

            var clipR = new Rect(r.x, r.y, clipW, r.height);
            var volR = new Rect(clipR.xMax + gap, r.y, volW, r.height);
            var varyR = new Rect(volR.xMax + gap, r.y, varyW, r.height);

            EditorGUI.PropertyField(clipR, property.FindPropertyRelative("clip"), GUIContent.none);
            var vol = property.FindPropertyRelative("volume");
            vol.floatValue = EditorGUI.Slider(volR, GUIContent.none, vol.floatValue, 0f, 1f);
            var vary = property.FindPropertyRelative("varyPitch");
            vary.boolValue = EditorGUI.ToggleLeft(varyR, new GUIContent("vary", "Small random pitch change (±4%) on each play"), vary.boolValue);

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }
}
