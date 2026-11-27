// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.util;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Honomin.ArmatureScaleSync.Editor
{
    // Exists only on an owned processing clone, and is removed before MA runs.
    internal sealed class PreviewInputRegistration : MonoBehaviour
    {
        internal Dictionary<Object, Object> Copies;
        internal static void Register(BuildContext context)
        {
            var request = context.AvatarRootObject.GetComponent<PreviewInputRegistration>();
            if (!request) return;
            IObjectRegistry registry = context.ObjectRegistry;
            foreach (var pair in request.Copies)
                registry.TryRegisterReplacedObject(registry.GetReference(pair.Key), pair.Value);
            Object.DestroyImmediate(request);
        }
    }

    // A real legacy NDMF AssetContainer exists during processing only. Displayed
    // output is detached before deleting this exclusively owned directory.
    internal sealed class PreviewAssetStorage : IDisposable
    {
        internal const string Prefix = "Assets/ASS-PreviewAssets-";
        internal readonly string Path = Prefix + Guid.NewGuid().ToString("N");
        private readonly string guid;
        internal PreviewAssetStorage()
        {
            guid = AssetDatabase.CreateFolder("Assets", Path.Substring(7));
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Could not create temporary preview assets.");
        }
        internal bool Owns(string path) => path == Path || path == Path + ".meta" || path.StartsWith(Path + "/", StringComparison.Ordinal);
        public void Dispose()
        {
            if (!AssetDatabase.IsValidFolder(Path)) return;
            if (AssetDatabase.AssetPathToGUID(Path) != guid || !AssetDatabase.DeleteAsset(Path))
                throw new InvalidOperationException("Temporary preview asset ownership changed; cleanup was stopped.");
        }

        internal static Dictionary<Object, Object> CopyGraph(GameObject root, Func<Object, bool> select,
            HashSet<Object> owned, IObjectRegistry registry = null)
        {
            var assets = root.ReferencedAssets(traverseSaved: true, includeScene: false)
                .Where(a => a && !(a is MonoScript) && !(a is Shader)).Distinct().ToArray();
            var all = assets.ToHashSet();
            var parents = new Dictionary<Object, List<Object>>();
            foreach (var asset in assets)
            {
                using (var serialized = new SerializedObject(asset))
                    foreach (var property in serialized.ObjectProperties())
                    {
                        var reference = property.objectReferenceValue;
                        if (!reference || !all.Contains(reference)) continue;
                        if (!parents.TryGetValue(reference, out var list)) parents[reference] = list = new List<Object>();
                        list.Add(asset);
                    }
            }
            // Copy ancestors too: a saved material may reference an unsaved texture.
            // Never rewrite that original material to point at our texture copy.
            var selected = assets.Where(select).ToHashSet();
            var queue = new Queue<Object>(selected);
            while (queue.Count > 0)
                if (parents.TryGetValue(queue.Dequeue(), out var list))
                    foreach (var parent in list) if (selected.Add(parent)) queue.Enqueue(parent);
            var copies = new Dictionary<Object, Object>();
            foreach (var asset in selected)
            {
                // Animator containers own strong native references. Instantiate
                // recursively remaps these before the rest of our graph exists,
                // which asserts in Unity 2022.3. Copy serialized containers first;
                // the common remap below reconnects their independently owned graph.
                Object copy;
                switch (asset)
                {
                    case AnimatorController _: copy = new AnimatorController(); break;
                    case AnimatorOverrideController _: copy = new AnimatorOverrideController(); break;
                    case AnimatorStateMachine _: copy = new AnimatorStateMachine(); break;
                    case AnimatorState _: copy = new AnimatorState(); break;
                    case AnimatorStateTransition _: copy = new AnimatorStateTransition(); break;
                    case AnimatorTransition _: copy = new AnimatorTransition(); break;
                    case BlendTree _: copy = new BlendTree(); break;
                    default: copy = Object.Instantiate(asset); break;
                }
                owned.Add(copy);
                if (asset is RuntimeAnimatorController || asset is AnimatorStateMachine || asset is AnimatorState
                    || asset is AnimatorTransitionBase || asset is BlendTree)
                    EditorUtility.CopySerialized(asset, copy);
                copy.name = asset.name;
                copy.hideFlags = HideFlags.None;
                if (asset is RenderTexture sourceTexture && copy is RenderTexture targetTexture && sourceTexture.IsCreated())
                { targetTexture.Create(); Graphics.CopyTexture(sourceTexture, targetTexture); }
                copies.Add(asset, copy);
                registry?.RegisterReplacedObject(asset, copy);
            }
            foreach (var target in root.GetComponentsInChildren<Component>(true).Where(c => c).Cast<Object>().Concat(copies.Values))
            {
                using (var serialized = new SerializedObject(target))
                {
                    var changed = false;
                    foreach (var property in serialized.ObjectProperties())
                        if (property.objectReferenceValue && copies.TryGetValue(property.objectReferenceValue, out var copy))
                        { property.objectReferenceValue = copy; changed = true; }
                    if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            return copies;
        }
    }

    // NDMF's standard serializer calls SaveAssets. During our synchronous build,
    // permit only its owned scratch files; unrelated dirty source assets stay dirty.
    internal sealed class PreviewAssetSaveGuard : AssetModificationProcessor
    {
        private static readonly HashSet<PreviewAssetStorage> active = new HashSet<PreviewAssetStorage>();
        private sealed class Scope : IDisposable
        {
            private readonly PreviewAssetStorage storage;
            internal Scope(PreviewAssetStorage storage) { this.storage = storage; active.Add(storage); }
            public void Dispose() => active.Remove(storage);
        }
        internal static IDisposable Protect(PreviewAssetStorage storage) => new Scope(storage);
        private static string[] OnWillSaveAssets(string[] paths) => active.Count == 0 ? paths
            : paths.Where(path => active.Any(storage => storage.Owns(path))).ToArray();
    }
}
