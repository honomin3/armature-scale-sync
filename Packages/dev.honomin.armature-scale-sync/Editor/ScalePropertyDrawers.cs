// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Honomin.ArmatureScaleSync.Editor
{
    [CustomPropertyDrawer(typeof(ScaleMode))]
    internal sealed class ScaleModeDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var choices = new List<string> { ScaleLocalization.T("Uniform"), ScaleLocalization.T("Advanced") };
            var field = new PopupField<string>(ScaleLocalization.T(property.displayName), choices, property.enumValueIndex == 1 ? 1 : 0)
            { showMixedValue = property.hasMultipleDifferentValues };
            var value = property.Copy();
            field.RegisterValueChangedCallback(e => { value.enumValueIndex = choices.IndexOf(e.newValue); value.serializedObject.ApplyModifiedProperties(); });
            field.TrackPropertyValue(value, p => { field.showMixedValue = p.hasMultipleDifferentValues; field.SetValueWithoutNotify(choices[p.enumValueIndex == 1 ? 1 : 0]); });
            return field;
        }
    }
    [CustomPropertyDrawer(typeof(TargetKinds))]
    internal sealed class ScaleTargetKindsDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var field = new MaskField(ScaleLocalization.T(property.displayName), new List<string>
            { ScaleLocalization.T("Clothing"), ScaleLocalization.T("Hair"), ScaleLocalization.T("Accessories") }, property.intValue)
            { showMixedValue = property.hasMultipleDifferentValues };
            var value = property.Copy();
            field.RegisterValueChangedCallback(e => { value.intValue = e.newValue & (int)TargetKinds.All; value.serializedObject.ApplyModifiedProperties(); });
            field.TrackPropertyValue(value, p => { field.showMixedValue = p.hasMultipleDifferentValues; field.SetValueWithoutNotify(p.intValue); });
            return field;
        }
    }
    [CustomPropertyDrawer(typeof(ScaleBinding))]
    internal sealed class ScaleBindingDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new Foldout { text = property.displayName.Replace("Element", ScaleLocalization.T("Binding")), value = property.isExpanded };
            root.RegisterValueChangedCallback(e => { if (e.target == root) property.isExpanded = e.newValue; });
            foreach (var name in new[] { "Enabled", "Kind", "Source", "Target" })
            {
                var child = property.FindPropertyRelative(name);
                var field = new PropertyField(child, ScaleLocalization.T(name));
                field.BindProperty(child);
                root.Add(field);
            }
            return root;
        }
    }
}
