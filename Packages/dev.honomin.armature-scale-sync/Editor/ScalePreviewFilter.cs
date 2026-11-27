// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using nadena.dev.ndmf.preview;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Honomin.ArmatureScaleSync.Editor
{
    internal static class PreviewSupport
    {
        internal const string Requirements = "Shared preview requires the supported NDMF 1.15 and MA 1.19 public API families. See the package README for the exact verified stable profile.";
#if ASS_SHARED_SHADOWS && ASS_MA_SHARED_SHADOWS
        internal const bool SharedAvailable=true;
#else
        internal const bool SharedAvailable = false;
#endif
    }

    internal sealed class ScalePreviewFilter : IRenderFilter
    {
        private readonly ConditionalWeakTable<PreviewContext, Dictionary<GameObject, FrameState>> states
            = new ConditionalWeakTable<PreviewContext, Dictionary<GameObject, FrameState>>();
        private FrameState StateFor(GameObject root)
        {
            var context = PreviewContext.Instance;
            var bucket = states.GetOrCreateValue(context);
            if (!bucket.TryGetValue(root, out var state))
            {
                state = new FrameState(context.ShadowBoneManager, () => bucket.Remove(root));
                bucket.Add(root, state);
            }
            return state;
        }
        // Run before MA and other transforming previews, so a repeated camera
        // starts without our prior contribution while preserving upstream input.
        internal sealed class RestoreFilter : IRenderFilter
        {
            private readonly ScalePreviewFilter owner;
            internal RestoreFilter(ScalePreviewFilter owner) { this.owner = owner; }
            public bool IsEnabled(ComputeContext context) => owner.IsEnabled(context);
            public ImmutableList<RenderGroup> GetTargetGroups(ComputeContext context) => owner.GetTargetGroups(context);
            public Task<IRenderFilterNode> Instantiate(RenderGroup group, IEnumerable<(Renderer, Renderer)> pairs, ComputeContext context)
                => Task.FromResult<IRenderFilterNode>(new RestoreNode(owner.StateFor(group.GetData<GameObject>())));
        }
        private sealed class RestoreNode : IRenderFilterNode
        {
            private readonly FrameState state;
            internal RestoreNode(FrameState state) { this.state = state; state.Retain(); }
            public RenderAspects WhatChanged => RenderAspects.Shapes;
            public void OnFrameGroup() => state.Restore();
            public void Dispose() => state.Release();
        }
        private sealed class FrameState
        {
            private readonly Scene scene;
            private readonly Transform marker;
            private readonly Action remove;
            private int references;
            private (Transform Bone, Vector3 Input, Vector3 Output)[] applied = Array.Empty<(Transform, Vector3, Vector3)>();
            internal FrameState(IShadowBoneManagerHandle manager, Action remove)
            {
                this.remove = remove;
                scene = EditorSceneManager.NewPreviewScene();
                var source = new GameObject("ASS preview pose checkpoint") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(source, scene);
                try { marker = manager.GetBone(source.transform); }
                catch { EditorSceneManager.ClosePreviewScene(scene); throw; }
            }
            internal void Retain() => references++;
            internal void Release()
            {
                if (--references != 0) return;
                remove();
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
                applied = Array.Empty<(Transform, Vector3, Vector3)>();
            }
            internal void Restore()
            {
                // The public shadow service resets this owned marker together
                // with source poses. No private NDMF frame counter is required.
                if (marker && marker.localPosition.Equals(Vector3.one))
                    foreach (var write in applied)
                        if (write.Bone && write.Bone.localScale.Equals(write.Output))
                            write.Bone.localScale = write.Input;
                if (marker) marker.localPosition = Vector3.zero;
            }
            internal void Apply((Transform Bone, Vector3 Factor)[] writes)
            {
                Restore(); // Also supports direct node execution without the early filter.
                if (applied.Length != writes.Length) applied = new (Transform, Vector3, Vector3)[writes.Length];
                for (var i = 0; i < writes.Length; i++)
                {
                    var write = writes[i];
                    if (!write.Bone) continue;
                    var input = write.Bone.localScale;
                    var output = Vector3.Scale(input, write.Factor);
                    applied[i] = (write.Bone, input, output);
                    write.Bone.localScale = output;
                }
                if (marker) marker.localPosition = Vector3.one;
            }
        }
        internal static readonly TogglablePreviewNode Enable = TogglablePreviewNode.Create(() => "Armature Scale Sync", "dev.honomin.armature-scale-sync/preview", true);
        public IEnumerable<TogglablePreviewNode> GetPreviewControlNodes()
        {
            yield return Enable;
        }
        public bool IsEnabled(ComputeContext context) => PreviewSupport.SharedAvailable && context.Observe(Enable.IsEnabled);
        public ImmutableList<RenderGroup> GetTargetGroups(ComputeContext context)
        {
#if ASS_SHARED_SHADOWS && ASS_MA_SHARED_SHADOWS
            var groups=new List<RenderGroup>();
            foreach(var root in context.GetAvatarRoots())
            {
                if(!root || (root.transform.parent && context.GetAvatarRoot(root.transform.parent.gameObject))) continue;
                var settings=context.GetComponentsInChildren<HierarchicalBoneScale>(root,true);
                if(settings.Length==0) continue;
                var sync=context.GetComponent<ArmatureScaleSync>(root);
                if(sync && !context.Observe(sync,s=>s.PreviewEnabled)) continue;
                var renderers=context.GetComponentsInChildren<Renderer>(root,true).Where(r=>r is MeshRenderer || r is SkinnedMeshRenderer);
                groups.Add(RenderGroup.For(renderers).WithData(root,(a,b)=>a==b));
            }
            return groups.ToImmutableList();
#else
            return ImmutableList<RenderGroup>.Empty;
#endif
        }

        public Task<IRenderFilterNode> Instantiate(RenderGroup group, IEnumerable<(Renderer, Renderer)> proxyPairs, ComputeContext context)
        {
#if ASS_SHARED_SHADOWS && ASS_MA_SHARED_SHADOWS
            var root=group.GetData<GameObject>();
            var plan=UnityScalePlan.Resolve(root,true,context);
            var manager=PreviewContext.Instance.ShadowBoneManager;
            // Borrow every affected hierarchy reference from NDMF. MA Scale Adjuster's mesh-only child
            // proxies remain children of these same shared bones; ASS does not recreate them.
            foreach(var transform in plan.Objects.Values)
            {
                context.Observe(transform.gameObject,g=>g.name);
                manager.GetBone(transform);
            }
            var writes=plan.Writes.Select(w=>(manager.GetBone(w.Key),w.Value)).ToArray();
            var proxies=plan.ProxyProjections.Select(p=>new BoneProxyDeltaPreview.Operation(p,manager.GetBone(p.Host),manager.GetBone(p.Target))).ToArray();
            return Task.FromResult<IRenderFilterNode>(new Node(writes,proxies,StateFor(root)));
#else
            return Task.FromResult<IRenderFilterNode>(new EmptyNode());
#endif
        }

        private sealed class EmptyNode : IRenderFilterNode
        {
            public RenderAspects WhatChanged => 0;
            public void Dispose()
            {
            }
        }

        private sealed class Node : IRenderFilterNode
        {
            private readonly (Transform Bone, Vector3 Factor)[] writes;
            private readonly BoneProxyDeltaPreview.Operation[] proxies;
            private readonly FrameState state;
            internal Node((Transform, Vector3)[] writes, BoneProxyDeltaPreview.Operation[] proxies, FrameState state)
            {
                this.writes = writes;
                this.proxies = proxies;
                this.state = state;
                state.Retain();
            }
            public RenderAspects WhatChanged => RenderAspects.Shapes;
            public void OnFrameGroup()
            {
                state.Apply(writes);
                foreach (var proxy in proxies)
                    proxy.Apply();
            }
            public void Dispose()
            { state.Release(); /* NDMF owns the borrowed shadows and renderer proxies. */
            }
        }
    }
}
