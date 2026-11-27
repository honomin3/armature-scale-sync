// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System.Collections.Generic;
using System.Linq;
using Honomin.ArmatureScaleSync.Core;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Honomin.ArmatureScaleSync.Editor
{
    [CustomEditor(typeof(HierarchicalBoneScale)), CanEditMultipleObjects]
    internal sealed class HierarchicalBoneScaleEditor : ScaleEditor
    {
    }
    [CustomEditor(typeof(ArmatureScaleSync)), CanEditMultipleObjects]
    internal sealed class ArmatureScaleSyncEditor : ScaleEditor
    {
    }

    internal abstract class ScaleEditor : UnityEditor.Editor
    {
        private VisualElement diagnostics;
        private VisualElement inspector, content, setup;
        private bool bonesExpanded;
        private bool languageRegistered;
        private bool refreshQueued;
        private readonly HashSet<string> expandedWarnings = new HashSet<string>();
        public override VisualElement CreateInspectorGUI()
        {
            inspector = new VisualElement();
            content = new VisualElement();
            inspector.Add(content);
            ScaleLocalization.ApplyFont(inspector);
            BuildContent();
            inspector.TrackSerializedObjectValue(serializedObject, _ => Refresh());
            if (!languageRegistered)
            {
                languageRegistered = true;
                ScaleLocalization.LanguageChanged += RefreshLanguage;
            }
            Undo.undoRedoPerformed -= Refresh;
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.hierarchyChanged -= Refresh;
            EditorApplication.hierarchyChanged += Refresh;
            ObjectChangeEvents.changesPublished -= Changed;
            ObjectChangeEvents.changesPublished += Changed;
            return inspector;
        }
        private void Changed(ref ObjectChangeEventStream changes)
        {
            if (refreshQueued) return;
            refreshQueued = true;
            EditorApplication.delayCall += RefreshAfterChange;
        }
        private void RefreshAfterChange() { refreshQueued = false; Refresh(); }
        private void RefreshLanguage() { if (this && target && content != null) { ScaleLocalization.ApplyFont(inspector); BuildContent(); } }
        private void BuildContent()
        {
            content.Clear();
            content.Add(ScaleLocalization.LanguageSelector());
            content.Add(new HelpBox(ScaleLocalization.T("Scale declarations affect descendants. Original transforms and assets are preserved during preview and build."), HelpBoxMessageType.Info));
            setup = new VisualElement();
            content.Add(setup);
            var fields = new VisualElement();
            InspectorElement.FillDefaultInspector(fields, serializedObject, this);
            foreach (var field in fields.Query<PropertyField>().ToList())
            {
                var property = serializedObject.FindProperty(field.bindingPath);
                if (property == null) continue;
                field.label = ScaleLocalization.T(property.displayName);
                field.tooltip = ScaleLocalization.T(property.tooltip);
            }
            fields.Bind(serializedObject);
            content.Add(fields);
            diagnostics = new VisualElement();
            content.Add(diagnostics);
            content.Add(new Button(() => MigrationWindow.Open((target as Component)?.transform)) { text = ScaleLocalization.T("Migrate an existing transform scale…") });
            var inspect = new Button(() => ProcessedAvatarWindow.Open(AvatarRoot()))
            { name = "ass-inspect-processed-avatar", text = ScaleLocalization.T("Inspect processed avatar…"), tooltip = PrefabModePolicy.IsOpen ? ScaleLocalization.T(PrefabModePolicy.SceneOnlyMessage) : "" };
            inspect.SetEnabled(!PrefabModePolicy.IsOpen);
            content.Add(inspect);
            Refresh();
        }
        private GameObject AvatarRoot() => ScaleSetupStatus.FindAvatar(target as Component);
        private void Refresh()
        {
            if (diagnostics == null || !target)
                return;
            var inspect = content.Q<Button>("ass-inspect-processed-avatar");
            inspect?.SetEnabled(!PrefabModePolicy.IsOpen);
            if (inspect != null) inspect.tooltip = PrefabModePolicy.IsOpen ? ScaleLocalization.T(PrefabModePolicy.SceneOnlyMessage) : "";
            diagnostics.Clear();
            setup.Clear();
            if (serializedObject.isEditingMultipleObjects)
            {
                diagnostics.Add(new HelpBox(ScaleLocalization.T("Select one avatar to inspect its complete sync diagnostics."), HelpBoxMessageType.Info));
                return;
            }
            var avatar = AvatarRoot();
            if (!avatar)
                return;
            ShowSetup(ScaleSetupStatus.Capture(avatar));
            var plan = UnityScalePlan.Resolve(avatar, true);
            if (plan.Diagnostics.Count == 0)
                return;
            diagnostics.Add(new Label(ScaleLocalization.T("Avatar-wide diagnostics")));
            // Only repetitive compatibility guidance is grouped. Errors and all
            // other warnings (including advanced scale/shear) stay expanded.
            var groups = plan.Diagnostics.Where(d => d.Severity == Severity.Warning && Summary(d.Code) != null)
                .GroupBy(d => d.Code).Where(g => g.Count() > 1).ToArray();
            var groupedCodes = new HashSet<string>(groups.Select(g => g.Key));
            foreach (var d in plan.Diagnostics.Where(d => d.Severity == Severity.Error || !groupedCodes.Contains(d.Code)))
                AddDiagnostic(diagnostics, plan, d);
            foreach (var group in groups)
            {
                diagnostics.Add(new HelpBox(group.Key + " (" + group.Count() + "): " + ScaleLocalization.T(Summary(group.Key)), HelpBoxMessageType.Warning));
                var code = group.Key;
                var details = new Foldout
                {
                    name = "ass-diagnostics-" + code,
                    text = ScaleLocalization.Format("Show affected objects and reasons ({0})", group.Count()),
                    value = expandedWarnings.Contains(code)
                };
                details.RegisterValueChangedCallback(e =>
                {
                    if (e.newValue) expandedWarnings.Add(code);
                    else expandedWarnings.Remove(code);
                });
                foreach (var d in group)
                    AddDiagnostic(details, plan, d);
                diagnostics.Add(details);
            }
        }
        private void ShowSetup(ScaleSetupStatus status)
        {
            setup.Add(new Label(ScaleLocalization.T("Setup and linked components")));
            var row = new VisualElement();
            var field = new ObjectField(ScaleLocalization.T("Root settings"))
            { name = "ass-setup-root", objectType = typeof(ArmatureScaleSync), allowSceneObjects = true, value = status.RootSettings };
            field.SetEnabled(false);
            row.Add(field);
            if (!status.RootSettings) row.Add(new Label(ScaleLocalization.T("Missing")));
            row.Add(new Button(() => Select(status.RootSettings ? status.RootSettings.gameObject : status.Avatar))
            { text = ScaleLocalization.T("Select avatar root") });
            setup.Add(row);
            if (target is ArmatureScaleSync)
            {
                var list = new Foldout { name = "ass-setup-bones", value = bonesExpanded,
                    text = ScaleLocalization.Format("Bone settings ({0}; enabled: {1})", status.Bones.Length, status.EnabledCount) };
                list.RegisterValueChangedCallback(e => { if (e.target == list) bonesExpanded = e.newValue; });
                foreach (var bone in status.Bones)
                {
                    AddLinkedObject(list, bone, ScaleSetupStatus.Path(bone.transform, status.Avatar.transform));
                    list.Add(new Label(ScaleLocalization.T(ScaleSetupStatus.EditorOnly(bone.transform) ? "EditorOnly (excluded)"
                        : !ScaleSetupStatus.Included(bone) ? "Disabled" : !bone.gameObject.activeInHierarchy ? "Inactive object (included)" : "Enabled")));
                }
                setup.Add(list);
            }
            foreach (var misplaced in status.MisplacedRoots)
                AddLinkedObject(setup, misplaced, ScaleLocalization.T("Misplaced root settings") + ": " + ScaleSetupStatus.Path(misplaced.transform, status.Avatar.transform));
        }
        private static void Select(GameObject gameObject) { Selection.activeGameObject = gameObject; EditorGUIUtility.PingObject(gameObject); }
        private static void AddLinkedObject(VisualElement container, Component component, string path)
        {
            var field = new ObjectField(path) { objectType = component.GetType(), allowSceneObjects = true, value = component };
            field.SetEnabled(false);
            container.Add(field);
            container.Add(new Button(() => Select(component.gameObject)) { text = ScaleLocalization.T("Select") });
        }
        private static string Summary(string code) => ScaleDiagnostics.WarningSummary(code);
        private static void AddDiagnostic(VisualElement container, UnityScalePlan plan, Diagnostic d)
        {
            container.Add(new HelpBox(d.Code + ": " + ScaleLocalization.T(d.Message), d.Severity == Severity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning));
            if (plan.Objects.TryGetValue(d.Target, out var related))
            {
                var field = new ObjectField(ScaleLocalization.T("Related object")) { objectType = typeof(Transform), allowSceneObjects = true, value = related };
                field.SetEnabled(false);
                container.Add(field);
            }
        }
        protected virtual void OnDisable()
        {
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.hierarchyChanged -= Refresh;
            ObjectChangeEvents.changesPublished -= Changed;
            EditorApplication.delayCall -= RefreshAfterChange;
            refreshQueued = false;
            ScaleLocalization.LanguageChanged -= RefreshLanguage;
            languageRegistered = false;
        }
    }
}
