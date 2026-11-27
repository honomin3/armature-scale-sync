// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System.Linq;
using System.Reflection;
using System;
using System.IO;
using Honomin.ArmatureScaleSync.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Honomin.ArmatureScaleSync.Tests
{
    internal sealed class ProcessedAvatarWindowTests
    {
        [Test, Category("PREVIEW_RENDERER_KINDS"), Category("DATA_001")]
        public void ProcessedViewRetainsParticlesAndRenderersWithoutAddingMeshFilters()
        {
            using (var f = new SyntheticAvatar())
            {
                foreach (var kind in new[] { typeof(ParticleSystem), typeof(LineRenderer), typeof(TrailRenderer), typeof(MeshRenderer) })
                {
                    var child = new GameObject("Synthetic " + kind.Name);
                    child.transform.SetParent(f.Root.transform, false);
                    child.AddComponent(kind);
                }
                var rigid = new GameObject("Synthetic static mesh");
                rigid.transform.SetParent(f.Root.transform, false);
                rigid.AddComponent<MeshFilter>().sharedMesh = f.Body.sharedMesh;
                rigid.AddComponent<MeshRenderer>().sharedMaterial = f.Body.sharedMaterial;
                using (var snapshot = ProcessedPreviewSnapshot.Create(f.Root))
                {
                    Assert.That(snapshot.Root.GetComponentsInChildren<Renderer>(true).Length, Is.EqualTo(7));
                    Assert.That(snapshot.Root.GetComponentsInChildren<MeshFilter>(true).Length, Is.EqualTo(1), "Only the authored static mesh has a MeshFilter.");
                    Assert.That(snapshot.Root.GetComponentInChildren<ParticleSystemRenderer>(), Is.Not.Null);
                }
            }
        }

        [TestCase(false), TestCase(true), Category("PREVIEW_ASSET_GRAPH"), Category("DATA_001")]
        public void ProceduralAnimatorGraphBuildsWithoutNativeCloneAssertions(bool overrideClip)
        {
            using (var f = new SyntheticAvatar())
            {
                var clip = f.Animate(f.Hips);
                f.Scale(f.Hips, .9f);
                var controller = (AnimatorController)f.Root.GetComponent<Animator>().runtimeAnimatorController;
                controller.AddParameter("Switch", AnimatorControllerParameterType.Bool);
                var machine = controller.layers[0].stateMachine;
                var idle = machine.AddState("Idle");
                idle.motion = clip;
                var transition = machine.defaultState.AddTransition(idle);
                transition.duration = .125f;
                transition.AddCondition(AnimatorConditionMode.If, 0, "Switch");
                var before = EditorJsonUtility.ToJson(controller);
                var beforeMachine = EditorJsonUtility.ToJson(machine);
                var beforeClip = EditorJsonUtility.ToJson(clip);
                var replacement = new AnimationClip { name = "Synthetic override" };
                var overrides = new AnimatorOverrideController(controller);
                try
                {
                    foreach (var axis in new[] { "x", "y", "z" })
                        AnimationUtility.SetEditorCurve(replacement, EditorCurveBinding.FloatCurve("Armature/Hips", typeof(Transform), "m_LocalScale." + axis), AnimationCurve.Linear(0, 3, 1, 4));
                    overrides[clip] = replacement;
                    if (overrideClip) f.Root.GetComponent<Animator>().runtimeAnimatorController = overrides;
                    using (var snapshot = ProcessedPreviewSnapshot.Create(f.Root))
                    {
                        var output = (AnimatorController)snapshot.Root.GetComponent<Animator>().runtimeAnimatorController;
                        var outputMachine = output.layers[0].stateMachine;
                        var outputTransition = outputMachine.defaultState.transitions.Single();
                        Assert.That(outputMachine.states.Select(s => s.state.name), Is.EquivalentTo(new[] { "Scale", "Idle" }));
                        Assert.That(outputTransition.destinationState, Is.SameAs(outputMachine.states.Single(s => s.state.name == "Idle").state));
                        Assert.That(outputTransition.duration, Is.EqualTo(.125f));
                        Assert.That(outputTransition.conditions.Single().parameter, Is.EqualTo("Switch"));
                        foreach (var state in outputMachine.states)
                        {
                            var motion = (AnimationClip)state.state.motion;
                            var binding = AnimationUtility.GetCurveBindings(motion)
                                .Single(b => b.path == "Armature/Hips" && b.propertyName == "m_LocalScale.x");
                            Assert.That(AnimationUtility.GetEditorCurve(motion, binding).Evaluate(.5f),
                                Is.EqualTo(overrideClip ? 3.15f : 1.35f).Within(1e-5f));
                        }
                        Assert.That(EditorUtility.IsPersistent(output), Is.False);
                    }
                    Assert.That(controller && clip, Is.True);
                    Assert.That(EditorUtility.IsPersistent(controller), Is.False);
                    Assert.That(EditorJsonUtility.ToJson(controller), Is.EqualTo(before));
                    Assert.That(EditorJsonUtility.ToJson(machine), Is.EqualTo(beforeMachine));
                    Assert.That(EditorJsonUtility.ToJson(clip), Is.EqualTo(beforeClip));
                }
                finally
                {
                    Object.DestroyImmediate(overrides);
                    Object.DestroyImmediate(replacement);
                    Object.DestroyImmediate(transition);
                    Object.DestroyImmediate(idle);
                }
            }
        }

        [Test, Category("INSPECTION_001"), Category("DATA_001"), Category("PREVIEW_ASSET_CONTAINER")]
        public void ContainerDependentPassBuildsWithoutSavingOrDestroyingSourceAssets()
        {
            var folder = "Assets/ASS-ContainerSource-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
            var material = new Material(Shader.Find("Unlit/Color")) { color = Color.blue };
            var path = folder + "/protected.mat";
            AssetDatabase.CreateAsset(material, path);
            var originalBytes = File.ReadAllBytes(path);
            material.color = Color.cyan;
            EditorUtility.SetDirty(material);
            var existingFolders = Directory.GetDirectories("Assets").OrderBy(p => p).ToArray();
            var scenes = EditorSceneManager.previewSceneCount;
            try
            {
                using (var f = new SyntheticAvatar())
                {
                    f.Scale(f.Hips, .9f);
                    f.Body.sharedMaterial = material;
                    f.Root.AddComponent<ReplacementRequest>().RequireAssetContainer = true;
                    var sourceMesh = f.Body.sharedMesh;
                    var sourceJson = EditorJsonUtility.ToJson(sourceMesh);
                    var expected = SyntheticAvatar.Vertices(f.Body).Select(v => f.Hips.position + (v - f.Hips.position) * .9f).ToArray();
                    for (var cycle = 0; cycle < 3; cycle++)
                    {
                        Mesh generated;
                        using (var snapshot = ProcessedPreviewSnapshot.Create(f.Root))
                        {
                            generated = SyntheticAvatar.Renderer(snapshot.Root, "Body").sharedMesh;
                            Assert.That(generated, Is.Not.SameAs(sourceMesh));
                            Assert.That(EditorUtility.IsPersistent(generated), Is.False, "Output must be detached from its temporary container before display.");
                            SyntheticAvatar.AssertVertices(expected, SyntheticAvatar.Vertices(SyntheticAvatar.Renderer(snapshot.Root, "Body")));
                            Assert.That(Directory.GetDirectories("Assets").OrderBy(p => p), Is.EqualTo(existingFolders), "A completed snapshot must leave no generated folder behind.");
                        }
                        Assert.That(generated == null, Is.True);
                        Assert.That(sourceMesh && material, Is.True);
                        Assert.That(EditorUtility.IsPersistent(sourceMesh), Is.False, "Serialization must never adopt a procedural source asset.");
                        Assert.That(EditorJsonUtility.ToJson(sourceMesh), Is.EqualTo(sourceJson));
                        Assert.That(File.ReadAllBytes(path), Is.EqualTo(originalBytes), "A preview build must not save unrelated dirty user assets.");
                        Assert.That(EditorUtility.IsDirty(material), Is.True);
                    }
                    AssetDatabase.SaveAssets(); // Outside preview processing: ordinary saving must still work.
                    Assert.That(File.ReadAllBytes(path), Is.Not.EqualTo(originalBytes), "The preview save guard must not remain active after processing.");
                }
                Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(scenes));
            }
            finally { AssetDatabase.DeleteAsset(folder); }
        }

        [Test, Category("INSPECTION_001"), Category("DATA_001"), Category("PREVIEW_ASSET_CONTAINER")]
        public void ContainerDependentFailureLeavesNoTemporaryFilesOrScenes()
        {
            var directories = Directory.GetDirectories("Assets").OrderBy(p => p).ToArray();
            var scenes = EditorSceneManager.previewSceneCount;
            using (var f = new SyntheticAvatar())
            {
                var request = f.Root.AddComponent<ReplacementRequest>();
                request.RequireAssetContainer = request.FailAfterAssetCreation = true;
                Assert.Throws<InvalidOperationException>(() => ProcessedPreviewSnapshot.Create(f.Root));
                Assert.That(f.Body.sharedMesh && f.Body.sharedMaterial, Is.True);
                Assert.That(EditorUtility.IsPersistent(f.Body.sharedMesh), Is.False);
            }
            Assert.That(Directory.GetDirectories("Assets").OrderBy(p => p), Is.EqualTo(directories));
            Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(scenes));
        }

        // Exercise our own UI command; no private MA/NDMF API is invoked.
        private static void Build(ProcessedAvatarWindow window) => typeof(ProcessedAvatarWindow)
            .GetMethod("BuildView", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);

        private static ProcessedAvatarWindow Open(GameObject source)
        {
            var window = ScriptableObject.CreateInstance<ProcessedAvatarWindow>();
            window.Show();
            window.CreateGUI();
            window.rootVisualElement.Q<ObjectField>().value = source;
            return window;
        }

        [Test, Category("PERF_002"), Category("DATA_001"), Category("INSPECTION_001"), Category("PREVIEW_ASSET_CONTAINER")]
        public void ProcessedInspectionRebuildAndCloseReleaseGeneratedAssetsAndPreserveSources()
        {
            using (var fixture = new SyntheticAvatar())
            {
                fixture.Scale(fixture.Hips, 1.2f);
                fixture.Root.AddComponent<ReplacementRequest>().RequireAssetContainer = true;
                var protectedAssets = new Object[] { fixture.Body.sharedMesh, fixture.Body.sharedMaterial, fixture.Outfit.sharedMesh, fixture.Outfit.sharedMaterial };
                var originalIds = Resources.FindObjectsOfTypeAll<Object>().Where(o => o).Select(o => o.GetInstanceID()).ToHashSet();
                var before = fixture.Root.GetComponentsInChildren<Component>(true).Where(c => c).Select(EditorJsonUtility.ToJson).ToArray();
                var scenes = EditorSceneManager.previewSceneCount;
                var window = Open(fixture.Root);
                var temporaryFolder = "Assets/ASS-Inspection-" + Guid.NewGuid().ToString("N");
                Object[] previous = System.Array.Empty<Object>();
                // Bound any pre-fix NDMF persistence to this test's unique folder.
                using (new nadena.dev.ndmf.OverrideTemporaryDirectoryScope(temporaryFolder))
                try
                {
                    for (var cycle = 0; cycle < 3; cycle++)
                    {
                        Build(window);
                        Assert.That(previous.All(o => !o), Is.True, "Rebuild must release the previous output assets and texture.");
                        var renderers = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>()
                            .Where(r => r && EditorSceneManager.IsPreviewScene(r.gameObject.scene)
                                && r.transform.root.name.StartsWith(fixture.Root.name) && !originalIds.Contains(r.GetInstanceID())).ToArray();
                        var generated = renderers.SelectMany(r => new Object[] { r.sharedMesh }.Concat(r.sharedMaterials.Cast<Object>()))
                            .Where(o => o && !originalIds.Contains(o.GetInstanceID())).Distinct().ToArray();
                        Assert.That(generated, Is.Not.Empty, "Real NDMF test pass must produce assets; an empty list cannot prove cleanup.");
                        Assert.That(generated.All(o => !EditorUtility.IsPersistent(o)), Is.True, "Inspection must not persist generated build assets into the project.");
                        var texture = window.rootVisualElement.Q<Image>(className: "processed-image").image as RenderTexture;
                        Assert.That(texture && texture.IsCreated(), Is.True, "The actual inspection image must render.");
                        var priorTarget = RenderTexture.active;
                        var pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                        try
                        {
                            RenderTexture.active = texture;
                            pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                            pixels.Apply();
                            var visible = pixels.GetPixels32().Count(c => c.b > 100 && c.b > c.r + 20);
                            Assert.That(visible, Is.GreaterThan(0), "The processed inspection must contain actual synthetic avatar pixels.");
                            TestContext.WriteLine("Inspection render " + cycle + ": " + visible + " avatar pixels.");
                        }
                        finally { RenderTexture.active = priorTarget; Object.DestroyImmediate(pixels); }
                        previous = generated.Concat(new Object[] { texture }).ToArray();
                    }
                }
                finally { window.Close(); AssetDatabase.DeleteAsset(temporaryFolder); }
                Assert.That(previous.All(o => !o), Is.True, "Closing inspection must release its final assets and texture.");
                Assert.That(protectedAssets.All(o => o), Is.True);
                Assert.That(fixture.Root.GetComponentsInChildren<Component>(true).Where(c => c).Select(EditorJsonUtility.ToJson).ToArray(), Is.EqualTo(before));
                Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(scenes));
                TestContext.WriteLine("Three real inspection renders/rebuilds released generated assets and RenderTextures; source serialization and procedural assets preserved.");
            }
        }

        [Test, Category("DATA_001"), Category("INSPECTION_001")]
        public void FailedProcessedInspectionImmediatelyClosesItsOwnedScene()
        {
            using (var fixture = new SyntheticAvatar())
            {
                fixture.Scale(fixture.Hips, 0);
                var scenes = EditorSceneManager.previewSceneCount;
                var window = Open(fixture.Root);
                var temporaryFolder = "Assets/ASS-Inspection-Failed-" + Guid.NewGuid().ToString("N");
                using (new nadena.dev.ndmf.OverrideTemporaryDirectoryScope(temporaryFolder))
                try
                {
                    Build(window);
                    Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(scenes), "Failed output must be released before closing the window.");
                    Assert.That(window.rootVisualElement.Q<Image>(className: "processed-image").image, Is.Null);
                    Assert.That(fixture.Hips.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(fixture.Body.sharedMesh && fixture.Outfit.sharedMesh, Is.True);
                }
                finally { window.Close(); AssetDatabase.DeleteAsset(temporaryFolder); }
            }
        }
    }
}
