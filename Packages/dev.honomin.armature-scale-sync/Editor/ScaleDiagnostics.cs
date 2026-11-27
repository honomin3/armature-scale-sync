// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using Honomin.ArmatureScaleSync.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.localization;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Honomin.ArmatureScaleSync.Editor
{
    internal static class ScaleDiagnostics
    {
        private sealed class ScaleError : SimpleError
        {
            private readonly (Diagnostic Diagnostic, ObjectReference Reference)[] entries;
            private Diagnostic Diagnostic => entries[0].Diagnostic;
            private bool Grouped => entries.Length > 1;
            public ScaleError(IEnumerable<Diagnostic> diagnostics, Func<Diagnostic, UnityEngine.Object> related)
            {
                entries = diagnostics.Select(d =>
                {
                    var obj = related(d);
                    return (d, obj ? ObjectRegistry.GetReference(obj) : null);
                }).ToArray();
                foreach (var entry in entries)
                    if (entry.Reference != null) AddReference(entry.Reference);
            }
            public override Localizer Localizer => ScaleLocalization.Messages;
            public override string TitleKey => "ass.title";
            public override string[] TitleSubst => new[] { Diagnostic.Code + (Grouped ? " (" + entries.Length + ")" : "") };
            public override string[] DetailsSubst => new[] { ScaleLocalization.T(Grouped ? WarningSummary(Diagnostic.Code) : Diagnostic.Message) };
            public override ErrorSeverity Severity => Diagnostic.Severity == Core.Severity.Error ? ErrorSeverity.Error : ErrorSeverity.NonFatal;
            public override string ToMessage() => base.ToMessage() + (Grouped ? "\n" + string.Join("\n", entries.Select(e =>
                (e.Reference?.ToString() ?? e.Diagnostic.Target) + ": " + ScaleLocalization.T(e.Diagnostic.Message))) : "");
            public override VisualElement CreateVisualElement(ErrorReport report)
            {
                var root = new VisualElement();
                var expanded = false;
                Action render = () =>
                {
                    root.Clear();
                    ScaleLocalization.ApplyFont(root);
                    root.Add(new Label(FormatTitle()));
                    root.Add(new HelpBox(FormatDetails(), Diagnostic.Severity == Core.Severity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning));
                    VisualElement details = root;
                    if (Grouped)
                    {
                        var foldout = new Foldout { name = "ass-diagnostics-" + Diagnostic.Code,
                            text = ScaleLocalization.Format("Show affected objects and reasons ({0})", entries.Length), value = expanded };
                        foldout.RegisterValueChangedCallback(e => expanded = e.newValue);
                        root.Add(foldout);
                        details = foldout;
                    }
                    foreach (var entry in entries)
                    {
                        if (Grouped) details.Add(new HelpBox(entry.Diagnostic.Code + ": " + ScaleLocalization.T(entry.Diagnostic.Message), HelpBoxMessageType.Warning));
                        AddRelatedObject(details, report, entry.Reference);
                    }
                };
                render();
                root.RegisterCallback<AttachToPanelEvent>(e =>
                {
                    if (e.target != root) return;
                    ScaleLocalization.LanguageChanged -= render;
                    ScaleLocalization.LanguageChanged += render;
                    render();
                });
                root.RegisterCallback<DetachFromPanelEvent>(e => { if (e.target == root) ScaleLocalization.LanguageChanged -= render; });
                return root;
            }
        }
        private static void AddRelatedObject(VisualElement container, ErrorReport report, ObjectReference reference)
        {
            if (reference == null) return;
            UnityEngine.Object related = null;
            try { if (report != null) reference.TryResolve(report, out related); }
            catch (ArgumentException) { } // Closed report scenes cannot resolve objects.
            if (!related)
            {
                container.Add(new Label(reference.ToString()));
                container.Add(new Label(ScaleLocalization.T("Related objects are no longer available; their source scene may have been closed.")));
                return;
            }
            var field = new ObjectField(ScaleLocalization.T("Related object"))
            { objectType = typeof(UnityEngine.Object), allowSceneObjects = true, value = related };
            field.SetEnabled(false);
            container.Add(field);
            container.Add(new Button(() => { if (related) { Selection.activeObject = related; EditorGUIUtility.PingObject(related); } })
            { text = ScaleLocalization.T("Select") });
        }
        internal static string WarningSummary(string code)
        {
            switch (code)
            {
                case "PROXY_SCALE": return "Bone Proxy Match Parent Scale is disabled. This may be intentional for existing accessories. ASS preserves the MA setting; check placement if needed.";
                case "PREVIEW_PROXY": return "Some Bone Proxy placements cannot be reproduced reliably in the live preview. Check their appearance in the processed avatar.";
                case "DYNAMICS": return "Hierarchy scaling affects PhysBones, colliders, contacts or constraints. Validate their behavior on the processed avatar.";
                default: return null;
            }
        }
        internal static void Report(IEnumerable<Diagnostic> diagnostics, Func<Diagnostic, UnityEngine.Object> related)
        {
            foreach (var group in diagnostics.GroupBy(d => (d.Code, d.Severity)))
            {
                if (group.Key.Severity == Core.Severity.Warning && WarningSummary(group.Key.Code) != null)
                    ErrorReport.ReportError(new ScaleError(group, related));
                else
                    foreach (var diagnostic in group) Report(diagnostic, related(diagnostic));
            }
        }
        internal static void Report(Diagnostic diagnostic, UnityEngine.Object related)
        {
            ErrorReport.ReportError(new ScaleError(new[] { diagnostic }, _ => related));
        }
    }
}
