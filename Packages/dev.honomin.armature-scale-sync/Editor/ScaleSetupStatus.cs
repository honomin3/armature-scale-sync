// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System.Linq;
using nadena.dev.ndmf.runtime;
using UnityEngine;

namespace Honomin.ArmatureScaleSync.Editor
{
    internal sealed class ScaleSetupStatus
    {
        internal const string MissingRoot = "Bone settings were found, but Armature Scale Sync is missing from the avatar root. Enabled bone multipliers still apply with default preview/animation behavior and MA/native inheritance; independent-rig bindings and root options require the root component.";
        internal const string MissingBones = "No Hierarchical Bone Scale settings were found in this avatar. The root component alone does not change scale; add bone settings to the body Armature or bones.";
        internal const string DisabledBones = "All bone settings are disabled or excluded as EditorOnly. No hierarchy multiplier is applied.";
        internal GameObject Avatar;
        internal ArmatureScaleSync RootSettings;
        internal HierarchicalBoneScale[] Bones;
        internal ArmatureScaleSync[] MisplacedRoots;
        internal int EnabledCount => Bones.Count(Included);

        internal static GameObject FindAvatar(Component component)
        {
            if (!component) return null;
            var root = RuntimeUtil.FindAvatarInParents(component.transform);
            return root ? root.gameObject : component.transform.root.gameObject;
        }
        internal static bool InScope(Component component, GameObject root)
        {
            var avatar = RuntimeUtil.FindAvatarInParents(component.transform);
            return !avatar || avatar == root.transform;
        }
        internal static bool EditorOnly(Transform transform)
        {
            for (var t = transform; t; t = t.parent)
                if (t.CompareTag("EditorOnly")) return true;
            return false;
        }
        internal static bool Included(HierarchicalBoneScale setting) => setting && setting.enabled && setting.ScaleEnabled && !EditorOnly(setting.transform);
        internal static ScaleSetupStatus Capture(GameObject root) => new ScaleSetupStatus
        {
            Avatar = root,
            RootSettings = root.GetComponent<ArmatureScaleSync>(),
            Bones = root.GetComponentsInChildren<HierarchicalBoneScale>(true).Where(h => InScope(h, root)).ToArray(),
            MisplacedRoots = root.GetComponentsInChildren<ArmatureScaleSync>(true).Where(s => s.gameObject != root && InScope(s, root)).ToArray()
        };
        internal static string Path(Transform target, Transform root)
        {
            if (target == root) return ScaleLocalization.T("(avatar root)");
            var parts = new System.Collections.Generic.List<string>();
            for (var t = target; t && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
