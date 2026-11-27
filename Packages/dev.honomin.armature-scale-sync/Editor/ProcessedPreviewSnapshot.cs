// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.platform;
using nadena.dev.ndmf.util;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Honomin.ArmatureScaleSync.Editor
{
    /// <summary>Explicit Scene-instance processing only; never a Prefab editing preview.</summary>
    internal sealed class ProcessedPreviewSnapshot : IDisposable
    {
        private static readonly HashSet<ProcessedPreviewSnapshot> active = new HashSet<ProcessedPreviewSnapshot>();
        private readonly HashSet<Object> assets = new HashSet<Object>();
        internal static int ActiveCount => active.Count;
        internal Scene Scene { get; private set; }
        internal GameObject Root { get; private set; }
        internal double ElapsedMilliseconds { get; private set; }

        internal static ProcessedPreviewSnapshot Create(GameObject source)
        {
            // Guard before cloning, allocating a Scene or creating asset storage.
            PrefabModePolicy.RequireSceneMode();
            if (!source || EditorUtility.IsPersistent(source))
                throw new ArgumentException("Preview requires an authoring instance.", nameof(source));
            var snapshot = new ProcessedPreviewSnapshot();
            var timer = Stopwatch.StartNew();
            var protectedObjects = new HashSet<int>(Resources.FindObjectsOfTypeAll<Object>().Where(o => o).Select(o => o.GetInstanceID()));
            foreach (var dependency in source.ReferencedAssets(traverseSaved: true, includeScene: false))
                if (dependency) protectedObjects.Add(dependency.GetInstanceID());
            try
            {
                snapshot.Scene = EditorSceneManager.NewPreviewScene();
                active.Add(snapshot);
                snapshot.Root = Object.Instantiate(source);
                snapshot.Root.name = source.name;
                snapshot.Root.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(snapshot.Root, snapshot.Scene);
                var inputCopies = PreviewAssetStorage.CopyGraph(snapshot.Root, asset => !EditorUtility.IsPersistent(asset), snapshot.assets);
                snapshot.Root.AddComponent<PreviewInputRegistration>().Copies = inputCopies;
                var platform = PlatformRegistry.GetPrimaryPlatformForAvatar(snapshot.Root) ?? GenericPlatform.Instance;
                using (var storage = new PreviewAssetStorage())
                using (PreviewAssetSaveGuard.Protect(storage))
                {
                    BuildContext context;
                    using (new OverrideTemporaryDirectoryScope(storage.Path))
                        context = AvatarProcessor.ProcessAvatar(snapshot.Root, platform);
                    if (!context.Successful)
                        throw new InvalidOperationException("The processed preview reported build errors. See the NDMF diagnostics.");
                    PreviewAssetStorage.CopyGraph(snapshot.Root, asset => storage.Owns(AssetDatabase.GetAssetPath(asset)), snapshot.assets, context.ObjectRegistry);
                }
                foreach (var camera in snapshot.Root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                return snapshot;
            }
            catch
            {
                snapshot.CollectAssets(protectedObjects);
                snapshot.Dispose();
                throw;
            }
            finally
            {
                snapshot.CollectAssets(protectedObjects);
                timer.Stop();
                snapshot.ElapsedMilliseconds = timer.Elapsed.TotalMilliseconds;
            }
        }

        private void CollectAssets(HashSet<int> protectedObjects)
        {
            if (!Root) return;
            foreach (var asset in Root.ReferencedAssets(traverseSaved: false, includeScene: false))
                if (asset && !(asset is GameObject) && !(asset is Component)
                    && !EditorUtility.IsPersistent(asset) && !protectedObjects.Contains(asset.GetInstanceID()))
                    assets.Add(asset);
        }
        internal static void DisposeAll()
        {
            foreach (var snapshot in active.ToArray()) snapshot.Dispose();
        }
        public void Dispose()
        {
            if (Scene.IsValid()) EditorSceneManager.ClosePreviewScene(Scene);
            active.Remove(this);
            Scene = default;
            Root = null;
            foreach (var asset in assets) if (asset) Object.DestroyImmediate(asset);
            assets.Clear();
        }
    }
}
