// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System;
using System.IO;
using System.Linq;
using Honomin.ArmatureScaleSync.Core;
using Honomin.ArmatureScaleSync.Editor;
using nadena.dev.ndmf;
using nadena.dev.ndmf.localization;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Honomin.ArmatureScaleSync.Tests
{
    /// <summary>Explicit native UI probe; creates no avatar or authoring assets.</summary>
    public sealed class DiagnosticsPlayModeProbe : EditorWindow
    {
        private const string Key = "dev.honomin.armature-scale-sync.diagnostics-play-probe";
        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            SessionState.SetInt(Key + ".reload", SessionState.GetInt(Key + ".reload", 0) + 1);
            Application.logMessageReceived += CaptureError;
        }
        private static void CaptureError(string message, string trace, LogType kind)
        {
            var directory = SessionState.GetString(Key, "");
            if (directory.Length == 0 || (kind != LogType.Error && kind != LogType.Exception && kind != LogType.Assert)) return;
            var repository = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            File.AppendAllText(Path.Combine(directory, "errors.jsonl"), JsonUtility.ToJson(new ErrorLine
                { message = message, stack = trace.Replace(repository, "<repository>"), kind = kind.ToString() }) + "\n");
        }
        [Serializable] private sealed class ErrorLine { public string message, stack, kind; }
        [Serializable] private sealed class Checkpoint
        {
            public bool playing, attached, font_valid;
            public int frames, paints, reload, font_id, material_id, owned_fonts, cards;
            public bool enter_play_options_enabled;
            public string enter_play_options;
            public string language, ndmf_language;
        }
        public static void Start(string directory)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("The Editor must be idle before this UI probe.");
            if (Resources.FindObjectsOfTypeAll<DiagnosticsPlayModeProbe>().Length != 0)
                throw new InvalidOperationException("Close the previous diagnostic probe first.");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "errors.jsonl"), "");
            SessionState.SetString(Key, directory);
            SessionState.SetString(Key + ".language", ScaleLocalization.Language);
            SessionState.SetInt(Key + ".paints", 0);
            ScaleLocalization.Language = "ja-jp";
            var window = CreateInstance<DiagnosticsPlayModeProbe>();
            window.titleContent = new GUIContent("ASS diagnostics lifecycle");
            window.position = new Rect(80, 100, 650, 500);
            window.ShowUtility();
            window.Focus();
        }
        public void CreateGUI()
        {
            rootVisualElement.Clear();
            // Match the NDMF host's inherited dynamic font, without changing its preference.
            LanguagePrefs.ApplyFontPreferences(rootVisualElement);
            var diagnostics = Enumerable.Range(0, 20).Select(i => new Diagnostic("DYNAMICS", Severity.Warning,
                "synthetic-" + i, "Hierarchy scaling affects a PhysBone, collider, contact or constraint. Validate its behavior on the processed avatar."));
            var errors = ErrorReport.CaptureErrors(() => ScaleDiagnostics.Report(diagnostics, _ => null));
            foreach (var error in errors) rootVisualElement.Add(error.TheError.CreateVisualElement(null));
            rootVisualElement.generateVisualContent += _ => SessionState.SetInt(Key + ".paints", SessionState.GetInt(Key + ".paints", 0) + 1);
        }
        public static string Observe(string directory, string name)
        {
            var window = Resources.FindObjectsOfTypeAll<DiagnosticsPlayModeProbe>().Single();
            var root = window.rootVisualElement.Children().First();
            var font = root.resolvedStyle.unityFontDefinition.fontAsset;
            var data = new Checkpoint
            {
                playing = EditorApplication.isPlaying, frames = Time.frameCount, attached = root.panel != null,
                paints = SessionState.GetInt(Key + ".paints", 0), reload = SessionState.GetInt(Key + ".reload", 0),
                font_valid = font && font.material && font.material.mainTexture,
                font_id = font ? font.GetInstanceID() : 0, material_id = font && font.material ? font.material.GetInstanceID() : 0,
                owned_fonts = Resources.FindObjectsOfTypeAll<FontAsset>().Count(f => f.name == "Armature Scale Sync Japanese UI"),
                language = ScaleLocalization.Language, ndmf_language = LanguagePrefs.Language,
                cards = window.rootVisualElement.Query<HelpBox>().ToList().Count(b => b.GetFirstAncestorOfType<Foldout>() == null)
                , enter_play_options_enabled = EditorSettings.enterPlayModeOptionsEnabled,
                enter_play_options = EditorSettings.enterPlayModeOptions.ToString()
            };
            root.MarkDirtyRepaint();
            window.rootVisualElement.MarkDirtyRepaint();
            window.Repaint();
            var json = JsonUtility.ToJson(data, true);
            File.WriteAllText(Path.Combine(directory, name + ".json"), json);
            return json;
        }
        public static void Finish()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<DiagnosticsPlayModeProbe>()) window.Close();
            ScaleLocalization.Language = SessionState.GetString(Key + ".language", "en-us");
            SessionState.EraseString(Key);
            SessionState.EraseString(Key + ".language");
        }
    }
}
