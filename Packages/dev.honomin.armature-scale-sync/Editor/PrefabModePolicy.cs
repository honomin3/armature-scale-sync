// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Honomin.ArmatureScaleSync.Editor
{
    // Match MA/NDMF: Prefab Stage is authoring only. No processing or substitute renderer.
    [InitializeOnLoad]
    internal static class PrefabModePolicy
    {
        internal const string SceneOnlyMessage = "Prefab Mode is for settings only. Close Prefab Mode and use an avatar instance in the Scene for live preview or processed inspection.";
        internal static bool IsOpen => PrefabStageUtility.GetCurrentPrefabStage() != null;
        static PrefabModePolicy()
        {
            PrefabStage.prefabStageOpened += _ => ProcessedPreviewSnapshot.DisposeAll();
            AssemblyReloadEvents.beforeAssemblyReload += ProcessedPreviewSnapshot.DisposeAll;
            EditorApplication.quitting += ProcessedPreviewSnapshot.DisposeAll;
        }
        internal static void RequireSceneMode()
        {
            if (IsOpen) throw new InvalidOperationException(SceneOnlyMessage);
        }
    }
}
