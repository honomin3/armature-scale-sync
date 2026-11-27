// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Honomin.ArmatureScaleSync.Editor;
using nadena.dev.ndmf.localization;
using nadena.dev.ndmf.runtime.components;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Honomin.ArmatureScaleSync.Tests
{
    public sealed class LocalizationAndSetupTests
    {
        private string priorLanguage;
        private string ndmfLanguage;
        private sealed class TestWindow : EditorWindow { }
        private static IEnumerator WaitForUi(System.Func<bool> ready)
        {
            var deadline = EditorApplication.timeSinceStartup + 3;
            while (!ready() && EditorApplication.timeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True, "The actual Editor UI change stream must update within the bounded wait.");
        }
        [SetUp] public void Before() { priorLanguage = ScaleLocalization.Language; ndmfLanguage = LanguagePrefs.Language; ScaleLocalization.Language = "en-US"; }
        [TearDown] public void After() { ScaleLocalization.Language = priorLanguage; Assert.That(LanguagePrefs.Language, Is.EqualTo(ndmfLanguage), "Our switch must never change NDMF/MA's preference."); }

        [UnityTest, Category("LOCALIZATION_UI")]
        public IEnumerator JapaneseTextOverridesInheritedFontAndRecoversDestroyedMaterial()
        {
            var window = ScriptableObject.CreateInstance<TestWindow>();
            var inherited = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset("Arial", "");
            try
            {
                window.ShowUtility();
                window.rootVisualElement.style.unityFontDefinition = new StyleFontDefinition(inherited);
                var root = new VisualElement();
                root.Add(new Label("日本語の診断：対象オブジェクトを確認してください。"));
                ScaleLocalization.Language = "ja-jp";
                ScaleLocalization.ApplyFont(root);
                window.rootVisualElement.Add(root);
                yield return null;
                var font = root.resolvedStyle.unityFontDefinition.fontAsset;
                Assert.That(font && font != inherited, Is.True, "Japanese UI must own an explicit TextCore definition, rather than inherit another plugin's dynamic font.");
                Assert.That(font.material, Is.Not.Null);
                Object.DestroyImmediate(font.material); // Reproduce Unity invalidating a dynamic font resource on Play exit.
                yield return WaitForUi(() =>
                {
                    var current = root.resolvedStyle.unityFontDefinition.fontAsset;
                    return current && current.material;
                });
                var repaired = root.resolvedStyle.unityFontDefinition.fontAsset;
                Assert.That(repaired.material.mainTexture, Is.Not.Null);
                window.Repaint();
                yield return null;
                var stable = repaired.GetInstanceID();
                for (var i = 0; i < 5; i++) { ScaleLocalization.ApplyFont(root); yield return null; }
                Assert.That(root.resolvedStyle.unityFontDefinition.fontAsset.GetInstanceID(), Is.EqualTo(stable), "A valid shared font must not be recreated per repaint.");
                ScaleLocalization.Language = "en-us";
                ScaleLocalization.ApplyFont(root);
                yield return null;
                Assert.That(root.resolvedStyle.unityFontDefinition.fontAsset, Is.EqualTo(inherited));
            }
            finally { window.Close(); Object.DestroyImmediate(inherited); }
        }

        [Test, Category("LOCALIZATION_UI"), Category("SETUP_UI")]
        public void OpenInspectorsSwitchLanguageAndLocateEachOtherWithoutAuthoringWrites()
        {
            using (var f = new SyntheticAvatar())
            {
                var h = f.Scale(f.Hips, 1.2f);
                var sync = f.Root.GetComponent<ArmatureScaleSync>();
                var before = EditorJsonUtility.ToJson(h) + EditorJsonUtility.ToJson(sync) + EditorJsonUtility.ToJson(f.Hips);
                var rootEditor = UnityEditor.Editor.CreateEditor(sync);
                var boneEditor = UnityEditor.Editor.CreateEditor(h);
                var window = ScriptableObject.CreateInstance<TestWindow>();
                try
                {
                    var rootUi = rootEditor.CreateInspectorGUI();
                    var boneUi = boneEditor.CreateInspectorGUI();
                    window.ShowUtility();
                    window.rootVisualElement.Add(rootUi);
                    window.rootVisualElement.Add(boneUi);
                    var selector = boneUi.Q<PopupField<string>>("ass-language");
                    Assert.That(selector, Is.Not.Null, "Both Inspectors need a language switch.");
                    Assert.That(rootUi.Q("ass-setup-bones").Query<ObjectField>().ToList().Any(v => v.value == h), Is.True);
                    Assert.That(boneUi.Q<ObjectField>("ass-setup-root").value, Is.EqualTo(sync));
                    selector.value = "日本語";
                    Assert.That(ScaleLocalization.Language, Is.EqualTo("ja-jp"));
                    Assert.That(boneUi.Query<PropertyField>().ToList().Any(v => v.bindingPath == "UniformMultiplier" && v.label == "均等倍率"), Is.True);
                    Assert.That(rootUi.Query<PropertyField>().ToList().Any(v => v.bindingPath == "AutoSync" && v.label == "追加同期の自動検出"), Is.True);
                    rootUi.Q<PopupField<string>>("ass-language").value = "English";
                    Assert.That(boneUi.Query<PropertyField>().ToList().Any(v => v.bindingPath == "UniformMultiplier" && v.label == "Uniform Multiplier"), Is.True);
                    Assert.That(EditorJsonUtility.ToJson(h) + EditorJsonUtility.ToJson(sync) + EditorJsonUtility.ToJson(f.Hips), Is.EqualTo(before));
                }
                finally { window.Close(); Object.DestroyImmediate(rootEditor); Object.DestroyImmediate(boneEditor); }
            }
        }

        [Test, Category("LOCALIZATION_UI")]
        public void NdmfReportsAndActualConsoleWarningsUseSelectedLanguageAndRetainDiagnosticCode()
        {
            using (var f = new SyntheticAvatar())
            {
                var h = f.Scale(f.Hips, 1);
                h.Mode = ScaleMode.Advanced;
                h.VectorMultiplier = new Vector3(1.2f, 1, 1);
                var logs = new List<string>();
                var window = ScriptableObject.CreateInstance<TestWindow>();
                Application.LogCallback collect = (message, trace, kind) => { if (message.Contains("NONUNIFORM")) logs.Add(message); };
                Application.logMessageReceived += collect;
                try
                {
                    f.Build();
                    var error = f.LastBuildContext.ErrorReport.Errors.Single(e => e.TheError.ToMessage().Contains("NONUNIFORM")).TheError;
                    window.ShowUtility();
                    var visual = error.CreateVisualElement(f.LastBuildContext.ErrorReport);
                    window.rootVisualElement.Add(visual);
                    StringAssert.Contains("Advanced nonuniform", error.ToMessage());
                    ScaleLocalization.Language = "ja-JP";
                    StringAssert.Contains("非均等", error.ToMessage(), "Existing report details must be translated when reopened after switching.");
                    Assert.That(visual.Query<HelpBox>().ToList().Any(b => b.text.Contains("非均等")), Is.True, "The attached NDMF report must update too.");
                    Assert.That(((nadena.dev.ndmf.SimpleError)error).References.Length, Is.GreaterThan(0));
                    f.Build();
                    Assert.That(logs.Any(s => s.Contains("Advanced nonuniform")), Is.True);
                    Assert.That(logs.Any(s => s.Contains("非均等")), Is.True, "NDMF's actual emitted warning must follow the selected language.");
                    Assert.That(f.Hips.localScale, Is.EqualTo(Vector3.one));
                }
                finally { Application.logMessageReceived -= collect; window.Close(); }
            }
        }

        [TestCase(false, false), TestCase(true, false), TestCase(false, true), TestCase(true, true), Category("SETUP_UI")]
        public void MissingComponentCombinationsAreDiagnosedAndRealBuildBehaviorIsPreserved(bool rootSetting, bool boneSetting)
        {
            using (var f = new SyntheticAvatar())
            {
                if (!rootSetting) Object.DestroyImmediate(f.Root.GetComponent<ArmatureScaleSync>());
                if (boneSetting) f.Scale(f.Hips, 1.2f);
                var diagnostics = UnityScalePlan.Resolve(f.Root, true).Diagnostics;
                Assert.That(diagnostics.Any(d => d.Code == "SETUP_ROOT_MISSING"), Is.EqualTo(boneSetting && !rootSetting));
                Assert.That(diagnostics.Any(d => d.Code == "SETUP_BONES_MISSING"), Is.EqualTo(rootSetting && !boneSetting));
                var result = f.Build();
                Assert.That(result.transform.Find("Armature/Hips").localScale.x, Is.EqualTo(boneSetting ? 1.2f : 1).Within(1e-6));
                Assert.That(result.GetComponentsInChildren<HierarchicalBoneScale>(true), Is.Empty);
                Assert.That(result.GetComponentsInChildren<ArmatureScaleSync>(true), Is.Empty);
                if (!boneSetting)
                {
                    var baseline = f.Build(true);
                    foreach (var name in new[] { "Body", "Outfit" })
                        SyntheticAvatar.AssertVertices(SyntheticAvatar.Vertices(SyntheticAvatar.Renderer(baseline, name)), SyntheticAvatar.Vertices(SyntheticAvatar.Renderer(result, name)));
                }
                Assert.That(f.Hips.localScale, Is.EqualTo(Vector3.one));
            }
        }

        [Test, Category("LOCALIZATION_UI")]
        public void InvalidScaleBuildErrorsKeepSeverityReferencesAndLocalizedConsoleDetails()
        {
            using (var f = new SyntheticAvatar())
            {
                f.Scale(f.Hips, 0);
                var logs = new List<string>();
                Application.LogCallback collect = (message, trace, kind) => { if (message.Contains("INVALID_SCALE")) logs.Add(message); };
                Application.logMessageReceived += collect;
                try
                {
                    ScaleLocalization.Language = "ja-jp";
                    Assert.Throws<AssertionException>(() => f.Build(), "An actual invalid scale must fail the real NDMF build.");
                    Assert.That(f.LastBuildContext.Successful, Is.False);
                    var error = f.LastBuildContext.ErrorReport.Errors.Single(e => e.TheError.ToMessage().Contains("INVALID_SCALE")).TheError as nadena.dev.ndmf.SimpleError;
                    Assert.That(error, Is.Not.Null);
                    Assert.That(error.Severity, Is.EqualTo(nadena.dev.ndmf.ErrorSeverity.Error));
                    Assert.That(error.References, Is.Not.Empty);
                    StringAssert.Contains("0以外", error.ToMessage());
                    Assert.That(logs.Any(s => s.Contains("INVALID_SCALE") && s.Contains("0以外")), Is.True);
                    ScaleLocalization.Language = "en-us";
                    StringAssert.Contains("finite, nonzero", error.ToMessage());
                    Assert.That(f.Hips.localScale, Is.EqualTo(Vector3.one));
                }
                finally { Application.logMessageReceived -= collect; }
            }
        }

        [Test, Category("SETUP_UI")]
        public void RootListsInactiveAndDisabledBonesInTheSameOutermostScopeAsNdmf()
        {
            using (var f = new SyntheticAvatar())
            {
                var h = f.Scale(f.Hips, 1.2f);
                var disabled = f.Scale(f.Chest, 1.1f);
                disabled.ScaleEnabled = false;
                f.Chest.gameObject.SetActive(false);
                var nested = SyntheticAvatar.Child(f.Root.transform, "NestedAvatar");
                nested.gameObject.AddComponent<NDMFAvatarRoot>();
                var nestedBone = nested.gameObject.AddComponent<HierarchicalBoneScale>();
                var separate = f.Own(new GameObject("SeparateAvatar"));
                separate.AddComponent<NDMFAvatarRoot>();
                var separateBone = separate.AddComponent<HierarchicalBoneScale>();
                var editor = UnityEditor.Editor.CreateEditor(f.Root.GetComponent<ArmatureScaleSync>());
                try
                {
                    var list = editor.CreateInspectorGUI().Q("ass-setup-bones");
                    Assert.That(list, Is.Not.Null);
                    // Public NDMF RuntimeUtil deliberately selects the outermost root, including nested markers.
                    Assert.That(nadena.dev.ndmf.runtime.RuntimeUtil.FindAvatarInParents(nestedBone.transform), Is.EqualTo(f.Root.transform));
                    CollectionAssert.AreEquivalent(new Object[] { h, disabled, nestedBone }, list.Query<ObjectField>().ToList().Select(v => v.value));
                    Assert.That(list.Query<ObjectField>().ToList().Any(v => v.value == separateBone), Is.False);
                    h.ScaleEnabled = false;
                    nestedBone.ScaleEnabled = false;
                    Assert.That(UnityScalePlan.Resolve(f.Root, true).Diagnostics.Any(d => d.Code == "SETUP_BONES_DISABLED"), Is.True);
                    Assert.That(f.Build().transform.Find("Armature/Hips").localScale, Is.EqualTo(Vector3.one));
                }
                finally { Object.DestroyImmediate(editor); }
            }
        }

        [Test, Category("SETUP_UI")]
        public void MisplacedRootIsReportedAndNeverTreatedAsTheAvatarRootSetting()
        {
            using (var f = new SyntheticAvatar())
            {
                Object.DestroyImmediate(f.Root.GetComponent<ArmatureScaleSync>());
                f.Chest.gameObject.AddComponent<ArmatureScaleSync>();
                var h = f.Scale(f.Hips, 1.2f);
                var plan = UnityScalePlan.Resolve(f.Root, true);
                Assert.That(plan.Diagnostics.Any(d => d.Code == "SYNC_ROOT"), Is.True);
                Assert.That(plan.Diagnostics.Any(d => d.Code == "SETUP_ROOT_MISSING"), Is.True);
                Assert.That(f.Build().transform.Find("Armature/Hips").localScale.x, Is.EqualTo(1.2f).Within(1e-6));
                Assert.That(h.transform.localScale, Is.EqualTo(Vector3.one));
            }
        }

        [Test, Category("LOCALIZATION_UI")]
        public void SwitchingOpenWindowsPreservesRenderedOutputAndMigrationSource()
        {
            using (var f = new SyntheticAvatar())
            {
                var h = f.Scale(f.Hips, 1.2f);
                var before = EditorJsonUtility.ToJson(h) + EditorJsonUtility.ToJson(f.Hips);
                var processed = ScriptableObject.CreateInstance<ProcessedAvatarWindow>();
                var migration = ScriptableObject.CreateInstance<MigrationWindow>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                try
                {
                    // Invoke only first-party window commands, never private Unity/MA/NDMF APIs.
                    typeof(ProcessedAvatarWindow).GetField("source", flags).SetValue(processed, f.Root);
                    typeof(MigrationWindow).GetField("selection", flags).SetValue(migration, f.Hips);
                    processed.CreateGUI(); processed.ShowUtility();
                    migration.CreateGUI(); migration.ShowUtility();
                    typeof(ProcessedAvatarWindow).GetMethod("BuildView", flags).Invoke(processed, null);
                    var texture = processed.rootVisualElement.Q<Image>(className: "processed-image").image as RenderTexture;
                    Assert.That(texture && texture.IsCreated(), Is.True);
                    migration.rootVisualElement.Q<PopupField<string>>("ass-language").value = "日本語";
                    Assert.That(processed.titleContent.text, Is.EqualTo("処理済みアバター"));
                    Assert.That(migration.titleContent.text, Is.EqualTo("スケールの移行"));
                    Assert.That(processed.rootVisualElement.Q<Image>(className: "processed-image").image, Is.SameAs(texture));
                    Assert.That(texture.IsCreated(), Is.True, "Language changes must reuse the existing view, not rebuild or release it.");
                    Assert.That(processed.rootVisualElement.Query<Button>().ToList().Any(b => b.text == "処理済み表示を作成"), Is.True);
                    Assert.That(EditorJsonUtility.ToJson(h) + EditorJsonUtility.ToJson(f.Hips), Is.EqualTo(before));
                    processed.Close();
                    Assert.That(!texture, Is.True, "Closing must still release the reused texture.");
                }
                finally { if (processed) processed.Close(); if (migration) migration.Close(); }
            }
        }

        [UnityTest, Category("SETUP_UI")]
        public IEnumerator LinkedListUpdatesAfterAddingRemovingAndUndoingBoneSettings()
        {
            using (var f = new SyntheticAvatar())
            {
                var editor = UnityEditor.Editor.CreateEditor(f.Root.GetComponent<ArmatureScaleSync>());
                var window = ScriptableObject.CreateInstance<TestWindow>();
                var ui = editor.CreateInspectorGUI();
                try
                {
                    window.ShowUtility(); window.rootVisualElement.Add(ui);
                    Assert.That(ui.Q("ass-setup-bones").Query<ObjectField>().ToList(), Is.Empty);
                    Undo.IncrementCurrentGroup();
                    Undo.AddComponent<HierarchicalBoneScale>(f.Hips.gameObject);
                    yield return WaitForUi(() => ui.Q("ass-setup-bones").Query<ObjectField>().ToList().Count == 1);
                    Assert.That(ui.Q("ass-setup-bones").Query<ObjectField>().ToList().Count, Is.EqualTo(1));
                    Undo.PerformUndo();
                    yield return WaitForUi(() => ui.Q("ass-setup-bones").Query<ObjectField>().ToList().Count == 0);
                    Assert.That(ui.Q("ass-setup-bones").Query<ObjectField>().ToList(), Is.Empty);
                    Undo.PerformRedo();
                    yield return WaitForUi(() => ui.Q("ass-setup-bones").Query<ObjectField>().ToList().Count == 1);
                    Assert.That(ui.Q("ass-setup-bones").Query<ObjectField>().ToList().Count, Is.EqualTo(1));
                    Assert.That(f.Hips.localScale, Is.EqualTo(Vector3.one));
                }
                finally { Undo.ClearUndo(f.Hips.gameObject); window.Close(); Object.DestroyImmediate(editor); }
            }
        }

        [UnityTest, Category("SETUP_UI")]
        public IEnumerator BoneOnlyLivePreviewMatchesTheActualProcessedBuild()
        {
            using (var f = new SyntheticAvatar())
            {
                Object.DestroyImmediate(f.Root.GetComponent<ArmatureScaleSync>());
                f.Scale(f.Hips, 1.2f);
                var build = f.Build();
                using (var capture = new PreviewCapture(f))
                {
                    yield return capture.WaitFor(() => capture.Vertices.ContainsKey("Body") && capture.Vertices.ContainsKey("Outfit"));
                    foreach (var name in new[] { "Body", "Outfit" })
                        SyntheticAvatar.AssertVertices(SyntheticAvatar.Vertices(SyntheticAvatar.Renderer(build, name)), capture.Vertices[name]);
                }
                Assert.That(f.Hips.localScale, Is.EqualTo(Vector3.one));
            }
        }
    }
}
