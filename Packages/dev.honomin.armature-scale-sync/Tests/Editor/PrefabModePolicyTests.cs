// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor.UIElements;
using Honomin.ArmatureScaleSync.Editor;
using nadena.dev.ndmf.preview;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Honomin.ArmatureScaleSync.Tests
{
    internal sealed class PrefabModePolicyTests
    {
        [Test, Category("INSPECTION_001"), Category("PERF_002")]
        public void RepeatedSnapshotsReleaseTheirOwnAssetsAndKeepPreexistingAssetsAlive()
        {
            using (var fixture = new SyntheticAvatar())
            {
                fixture.Scale(fixture.Hips, 1.2f);
                fixture.Root.AddComponent<ReplacementRequest>().CloneRendererAssets = true;
                var protectedAssets = new Object[] { fixture.Body.sharedMesh, fixture.Body.sharedMaterial, fixture.Outfit.sharedMesh, fixture.Outfit.sharedMaterial };
                var protectedIds = Resources.FindObjectsOfTypeAll<Object>().Where(o => o).Select(o => o.GetInstanceID()).ToHashSet();
                var before = Components(fixture.Root);
                var scenes = EditorSceneManager.previewSceneCount;
                var released = 0;
                for (var cycle = 0; cycle < 5; cycle++)
                {
                    var snapshot = ProcessedPreviewSnapshot.Create(fixture.Root);
                    var output = snapshot.Root;
                    var scene = snapshot.Scene;
                    var outputComponents = output.GetComponentsInChildren<Component>(true).Where(c => c).Cast<Object>().ToArray();
                    var explicitAssets = output.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .SelectMany(r => new Object[] { r.sharedMesh }.Concat(r.sharedMaterials.Cast<Object>())).ToArray();
                    var owned = explicitAssets
                        .Where(o => o && !(o is GameObject) && !(o is Component) && !EditorUtility.IsPersistent(o) && !protectedIds.Contains(o.GetInstanceID())).ToArray();
                    try { Assert.That(owned, Is.Not.Empty, "The real test-plugin pass must generate assets to exercise disposal. Actual dependencies="
                        + string.Join(";", EditorUtility.CollectDependencies(outputComponents).Where(o => o is Mesh || o is Material)
                            .Select(o => o.name + ":persistent=" + EditorUtility.IsPersistent(o) + ":preexisting=" + protectedIds.Contains(o.GetInstanceID())))
                        + "; request still present=" + (bool)output.GetComponent<ReplacementRequest>()
                        + "; renderers=" + output.GetComponentsInChildren<Renderer>(true).Length
                        + "; explicit assets=" + string.Join(";", explicitAssets.Where(o => o).Select(o => o.name + ":persistent=" + EditorUtility.IsPersistent(o) + ":preexisting=" + protectedIds.Contains(o.GetInstanceID())))); }
                    finally { snapshot.Dispose(); }
                    Assert.That(output == null && !scene.IsValid(), Is.True);
                    Assert.That(owned.All(o => !o), Is.True, "Every newly reachable asset owned by this snapshot must be destroyed.");
                    Assert.That(protectedAssets.All(o => o), Is.True, "Pre-existing procedural assets are not owned by a snapshot.");
                    Assert.That(Components(fixture.Root), Is.EqualTo(before));
                    Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(scenes));
                    released += owned.Length;
                }
                TestContext.WriteLine("Five real snapshot/dispose cycles released " + released + " generated assets and all five owned Scenes.");
            }
        }

        [Test, Category("INSPECTION_001")]
        public void FailedProcessedPreviewClosesItsOwnedSceneAndPreservesTheInvalidSource()
        {
            using (var fixture = new SyntheticAvatar())
            {
                fixture.Scale(fixture.Hips, 0);
                var before = Components(fixture.Root);
                var scenes = EditorSceneManager.previewSceneCount;
                Assert.Throws<InvalidOperationException>(() => ProcessedPreviewSnapshot.Create(fixture.Root));
                Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(scenes));
                Assert.That(Components(fixture.Root), Is.EqualTo(before));
                Assert.That(fixture.Body.sharedMesh && fixture.Outfit.sharedMesh, Is.True);
            }
        }

        [UnityTest, Category("PREFAB_AUTHORING_ONLY"), Category("PREFAB_EDIT_PERF"), Category("PREVIEW_RENDERER_KINDS"), Category("DATA_001")]
        public IEnumerator OpeningEditingAndUndoInPrefabNeverRunAnyBuild()
        {
            var folder = Folder();
            var oldAutoSave = EditorSettings.prefabModeAllowAutoSave;
            var group = -1;
            try
            {
                SaveFixture(folder);
                var files = Directory.GetFiles(folder);
                var bytes = files.Select(File.ReadAllBytes).ToArray();
                var builds = BeforeScaleProbe.Executions;
                var foreign = ReplacementProbe.ContainerCalls;
                var stage = PrefabStageUtility.OpenPrefab(folder + "/source.prefab");
                yield return NativeReady();
                Assert.That(PrefabModePolicy.IsOpen, Is.True);
                var root = stage.prefabContentsRoot;
                var before = Components(root);
                var transforms = root.GetComponentsInChildren<Transform>(true).ToDictionary(t => t, EditorJsonUtility.ToJson);
                var sourceMesh = root.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMesh;
                var meshJson = EditorJsonUtility.ToJson(sourceMesh);
                var directories = Directory.GetDirectories("Assets").OrderBy(x => x).ToArray();
                Assert.That(BeforeScaleProbe.Executions, Is.EqualTo(builds), "Even initial entry must run zero build passes.");
                Assert.That(ReplacementProbe.ContainerCalls, Is.EqualTo(foreign));
                Assert.That(ProcessedPreviewSnapshot.ActiveCount, Is.Zero);
                Assert.That(stage.scene.isDirty, Is.False);
                EditorSettings.prefabModeAllowAutoSave = false;
                Undo.IncrementCurrentGroup();
                group = Undo.GetCurrentGroup();
                var setting = new SerializedObject(root.GetComponentInChildren<HierarchicalBoneScale>(true));
                var sync = new SerializedObject(root.GetComponent<ArmatureScaleSync>());
                for (var step = 0; step < 40; step++)
                {
                    setting.Update();
                    setting.FindProperty("Mode").enumValueIndex = step % 2;
                    setting.FindProperty("UniformMultiplier").floatValue = 1 + step * .01f;
                    setting.FindProperty("VectorMultiplier").vector3Value = new Vector3(1.2f, .8f + step * .001f, 1.1f);
                    setting.ApplyModifiedProperties();
                    sync.Update();
                    sync.FindProperty("PreviewEnabled").boolValue = step % 2 == 0;
                    sync.ApplyModifiedProperties();
                    yield return null;
                    Assert.That(BeforeScaleProbe.Executions, Is.EqualTo(builds));
                    Assert.That(ReplacementProbe.ContainerCalls, Is.EqualTo(foreign));
                    Assert.That(ProcessedPreviewSnapshot.ActiveCount, Is.Zero);
                    foreach (var pair in transforms) Assert.That(EditorJsonUtility.ToJson(pair.Key), Is.EqualTo(pair.Value));
                }
                var other = new SerializedObject(root.GetComponentInChildren<ParticleSystem>(true).transform);
                for (var step = 0; step < 20; step++)
                {
                    other.Update();
                    other.FindProperty("m_LocalPosition").vector3Value = Vector3.right * (step + 1);
                    other.ApplyModifiedProperties();
                    yield return null;
                    Assert.That(BeforeScaleProbe.Executions, Is.EqualTo(builds));
                    Assert.That(ReplacementProbe.ContainerCalls, Is.EqualTo(foreign));
                }
                Assert.That(Resources.FindObjectsOfTypeAll<SceneView>().All(v => v.rootVisualElement.Q<Button>("ass-prepare-edit-preview") == null), Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                Undo.PerformUndo();
                yield return null;
                Assert.That(Components(root), Is.EqualTo(before));
                Undo.PerformRedo();
                yield return null;
                Assert.That(root.GetComponentInChildren<HierarchicalBoneScale>(true).Mode, Is.EqualTo(ScaleMode.Advanced));
                Undo.RevertAllDownToGroup(group);
                group = -1;
                yield return null;
                Assert.That(Components(root), Is.EqualTo(before));
                Assert.That(EditorJsonUtility.ToJson(sourceMesh), Is.EqualTo(meshJson));
                Assert.That(stage.scene.isDirty, Is.False);
                Assert.That(Directory.GetDirectories("Assets").OrderBy(x => x), Is.EqualTo(directories));
                for (var i = 0; i < files.Length; i++) Assert.That(File.ReadAllBytes(files[i]), Is.EqualTo(bytes[i]));
                Assert.That(BeforeScaleProbe.Executions, Is.EqualTo(builds));
                Assert.That(ReplacementProbe.ContainerCalls, Is.EqualTo(foreign));
                TestContext.WriteLine("Prefab entry, 40 numeric/mode/toggle edits, 20 unrelated edits, Undo and Redo: zero avatar/foreign build passes and zero processed snapshots.");
            }
            finally
            {
                if (group >= 0) Undo.RevertAllDownToGroup(group);
                StageUtility.GoToMainStage();
                EditorSettings.prefabModeAllowAutoSave = oldAutoSave;
                AssetDatabase.DeleteAsset(folder);
                PropCacheDebug.InvalidateAllCaches(); ComputeContext.FlushInvalidates();
            }
        }

        [UnityTest, Category("PREFAB_AUTHORING_ONLY"), Category("INSPECTION_001")]
        public IEnumerator PrefabModeBlocksDirectAndWindowProcessingThenSceneProcessingStillWorks()
        {
            var folder = Folder();
            var window = ScriptableObject.CreateInstance<ProcessedAvatarWindow>();
            try
            {
                SaveFixture(folder);
                var sceneRoot = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/source.prefab"));
                try
                {
                    window.Show(); window.CreateGUI();
                    window.rootVisualElement.Q<ObjectField>().value = sceneRoot;
                    Build(window);
                    Assert.That(ProcessedPreviewSnapshot.ActiveCount, Is.EqualTo(1));
                    Assert.That(window.rootVisualElement.Q<Image>(className: "processed-image").image, Is.Not.Null);
                    var builds = BeforeScaleProbe.Executions;
                    var foreign = ReplacementProbe.ContainerCalls;
                    var stage = PrefabStageUtility.OpenPrefab(folder + "/source.prefab");
                    yield return NativeReady();
                    var directories = Directory.GetDirectories("Assets").OrderBy(x => x).ToArray();
                    Assert.That(ProcessedPreviewSnapshot.ActiveCount, Is.Zero, "Entering Prefab Mode must release an existing processed Scene.");
                    Assert.That(window.rootVisualElement.Q<Image>(className: "processed-image").image, Is.Null);
                    var button = window.rootVisualElement.Q<Button>("ass-build-processed-view");
                    Assert.That(button.enabledSelf, Is.False);
                    var error = Assert.Throws<InvalidOperationException>(() => ProcessedPreviewSnapshot.Create(stage.prefabContentsRoot));
                    Assert.That(error.Message, Is.EqualTo(PrefabModePolicy.SceneOnlyMessage));
                    Assert.Throws<InvalidOperationException>(() => ProcessedPreviewSnapshot.Create(sceneRoot));
                    Build(window); // Deliberately bypass the disabled button: the command must guard too.
                    Assert.That(window.rootVisualElement.Query<Label>().ToList().Any(l => l.text == ScaleLocalization.T(PrefabModePolicy.SceneOnlyMessage)), Is.True);
                    Assert.That(BeforeScaleProbe.Executions, Is.EqualTo(builds));
                    Assert.That(ReplacementProbe.ContainerCalls, Is.EqualTo(foreign));
                    Assert.That(ProcessedPreviewSnapshot.ActiveCount, Is.Zero);
                    Assert.That(Directory.GetDirectories("Assets").OrderBy(x => x), Is.EqualTo(directories));
                    var editor = UnityEditor.Editor.CreateEditor(stage.prefabContentsRoot.GetComponent<ArmatureScaleSync>());
                    try { Assert.That(editor.CreateInspectorGUI().Q<Button>("ass-inspect-processed-avatar").enabledSelf, Is.False); }
                    finally { Object.DestroyImmediate(editor); }
                    StageUtility.GoToMainStage();
                    yield return NativeReady();
                    Assert.That(button.enabledSelf, Is.True);
                    Build(window);
                    Assert.That(BeforeScaleProbe.Executions, Is.EqualTo(builds + 1));
                    Assert.That(ReplacementProbe.ContainerCalls, Is.EqualTo(foreign + 1));
                    Assert.That(window.rootVisualElement.Q<Image>(className: "processed-image").image, Is.Not.Null);
                }
                finally { Object.DestroyImmediate(sceneRoot); }
            }
            finally
            {
                window.Close(); StageUtility.GoToMainStage(); AssetDatabase.DeleteAsset(folder);
                PropCacheDebug.InvalidateAllCaches(); ComputeContext.FlushInvalidates();
            }
        }

        [UnityTest, Category("PREFAB_AUTHORING_ONLY"), Category("PREVIEW_003")]
        public IEnumerator NativePrefabSelectionAndSceneLivePreviewUseTheNormalWorkflow()
        {
            var folder = Folder();
            GameObject instance = null;
            Action<SceneView> locate = null;
            var view = SceneView.lastActiveSceneView;
            var oldPivot = view.pivot; var oldRotation = view.rotation; var oldSize = view.size; var oldOrtho = view.orthographic;
            var oldSelection = Selection.objects;
            var group = -1;
            try
            {
                SaveFixture(folder);
                var builds = BeforeScaleProbe.Executions;
                var foreign = ReplacementProbe.ContainerCalls;
                var stage = PrefabStageUtility.OpenPrefab(folder + "/source.prefab");
                yield return NativeReady();
                var root = stage.prefabContentsRoot;
                var before = Components(root);
                var body = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Body");
                var vertices = SyntheticAvatar.Vertices(body);
                var center = vertices.Aggregate(Vector3.zero, (a, b) => a + b) / vertices.Length;
                view.orthographic = true;
                view.LookAtDirect(center, Quaternion.Euler(0, 180, 0), .5f);
                var located = false;
                Vector2 mouse = default;
                locate = drawing =>
                {
                    if (drawing != view) return;
                    if (Event.current.type == EventType.MouseUp)
                    {
                        var allowed = root.GetComponentsInChildren<Renderer>(true).Select(r => r.gameObject).ToArray();
                        Selection.activeGameObject = HandleUtility.PickGameObject(Event.current.mousePosition, false, null, allowed);
                    }
                    if (Event.current.type == EventType.Repaint)
                    {
                        mouse = GUIUtility.GUIToScreenPoint(HandleUtility.WorldToGUIPoint(center)) - view.position.position;
                        located = true;
                    }
                };
                SceneView.beforeSceneGui += locate;
                for (var i = 0; i < 180 && !located; i++) { view.Repaint(); yield return null; }
                Assert.That(located, Is.True);
                Selection.objects = Array.Empty<Object>();
                view.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = mouse }); yield return null;
                view.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = mouse }); yield return null;
                Assert.That(Selection.activeGameObject, Is.Not.Null);
                Assert.That(Selection.activeGameObject.scene, Is.EqualTo(stage.scene));
                Assert.That(Components(root), Is.EqualTo(before));
                Assert.That(stage.scene.isDirty, Is.False);
                SceneView.beforeSceneGui -= locate; locate = null;
                StageUtility.GoToMainStage(); yield return null;
                instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/source.prefab"));
                var hips = instance.transform.Find("Armature/Hips");
                var baseline = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r => r.name, SyntheticAvatar.Vertices);
                var sourceTransforms = instance.GetComponentsInChildren<Transform>(true).ToDictionary(t => t, EditorJsonUtility.ToJson);
                using (var capture = new PreviewCapture(instance))
                {
                    bool Matches(float scale) => baseline.All(pair => capture.Vertices.TryGetValue(pair.Key, out var actual)
                        && actual.Length == pair.Value.Length && pair.Value.Zip(actual, (a, b) => Vector3.Distance(hips.position + (a - hips.position) * scale, b)).All(d => d <= 1e-4f));
                    yield return capture.WaitFor(() => Matches(1.2f));
                    Undo.IncrementCurrentGroup(); group = Undo.GetCurrentGroup();
                    var field = new SerializedObject(instance.GetComponentInChildren<HierarchicalBoneScale>(true));
                    field.FindProperty("UniformMultiplier").floatValue = 1.4f;
                    field.ApplyModifiedProperties(); Undo.FlushUndoRecordObjects();
                    yield return capture.WaitFor(() => Matches(1.4f));
                    Undo.PerformUndo();
                    yield return capture.WaitFor(() => Matches(1.2f));
                    foreach (var pair in sourceTransforms) Assert.That(EditorJsonUtility.ToJson(pair.Key), Is.EqualTo(pair.Value));
                }
                Assert.That(BeforeScaleProbe.Executions, Is.EqualTo(builds), "Normal NDMF preview is not an avatar build.");
                Assert.That(ReplacementProbe.ContainerCalls, Is.EqualTo(foreign));
            }
            finally
            {
                if (locate != null) SceneView.beforeSceneGui -= locate;
                if (group >= 0) Undo.RevertAllDownToGroup(group);
                StageUtility.GoToMainStage();
                if (instance) Object.DestroyImmediate(instance);
                Selection.objects = oldSelection.Where(o => o).ToArray();
                view.orthographic = oldOrtho; view.LookAtDirect(oldPivot, oldRotation, oldSize);
                AssetDatabase.DeleteAsset(folder);
                PropCacheDebug.InvalidateAllCaches(); ComputeContext.FlushInvalidates();
            }
        }

        private static string Folder()
        {
            Assert.That(PrefabStageUtility.GetCurrentPrefabStage(), Is.Null);
            var folder = "Assets/ASS-PrefabPolicy-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
            return folder;
        }
        private static void SaveFixture(string folder)
        {
            using (var fixture = new SyntheticAvatar())
            {
                fixture.Scale(fixture.Hips, 1.2f);
                fixture.Root.AddComponent<ReplacementRequest>().RequireAssetContainer = true;
                var particle = new GameObject("Synthetic particles"); particle.transform.SetParent(fixture.Root.transform, false);
                var main = particle.AddComponent<ParticleSystem>().main; main.playOnAwake = false;
                foreach (var renderer in new[] { fixture.Body, fixture.Outfit })
                {
                    var mesh = Object.Instantiate(renderer.sharedMesh);
                    var material = Object.Instantiate(renderer.sharedMaterial);
                    AssetDatabase.CreateAsset(mesh, folder + "/" + renderer.name + ".asset");
                    AssetDatabase.CreateAsset(material, folder + "/" + renderer.name + ".mat");
                    renderer.sharedMesh = mesh; renderer.sharedMaterial = material;
                }
                PrefabUtility.SaveAsPrefabAsset(fixture.Root, folder + "/source.prefab");
            }
        }
        private static IEnumerator NativeReady()
        {
            Assert.That(SceneView.lastActiveSceneView, Is.Not.Null);
            SceneView.lastActiveSceneView.Focus();
            for (var i = 0; i < 6; i++) { SceneView.RepaintAll(); yield return null; }
        }
        private static void Build(ProcessedAvatarWindow window) => typeof(ProcessedAvatarWindow)
            .GetMethod("BuildView", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
        private static string Components(GameObject root) => string.Join("\n", root.GetComponentsInChildren<Component>(true).Where(c => c).Select(EditorJsonUtility.ToJson));
    }
}
