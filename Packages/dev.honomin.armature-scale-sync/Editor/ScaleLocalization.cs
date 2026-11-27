// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf.localization;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Honomin.ArmatureScaleSync.Editor
{
    // Editor-only preference; never mutate avatar data or NDMF's global language selection.
    internal static class ScaleLocalization
    {
        private const string PreferenceKey = "dev.honomin.armature-scale-sync.language";
        private const string FontKey = PreferenceKey + ".japanese-font-v2";
        private static string language = EditorPrefs.GetString(PreferenceKey, Application.systemLanguage == SystemLanguage.Japanese ? "ja-jp" : "en-us").ToLowerInvariant();
        private static FontAsset japaneseFont = EditorUtility.InstanceIDToObject(SessionState.GetInt(FontKey, 0)) as FontAsset;
        private static bool fontSearched;
        private static readonly HashSet<VisualElement> fontRoots = new HashSet<VisualElement>();
        internal static event Action LanguageChanged;
        internal static string Language
        {
            get => language;
            set
            {
                var next = value.StartsWith("ja", StringComparison.OrdinalIgnoreCase) ? "ja-jp" : "en-us";
                if (next == language) return;
                language = next;
                EditorPrefs.SetString(PreferenceKey, next);
                RefreshFonts();
                LanguageChanged?.Invoke();
            }
        }
        static ScaleLocalization()
        {
            // Native text meshes can outlive a domain reload. Retain the explicit
            // TextCore asset and repair invalid resources after Play/Scene changes.
            EditorApplication.quitting += ReleaseFont;
            EditorApplication.playModeStateChanged += _ =>
            {
                RefreshFonts();
                EditorApplication.delayCall += RefreshFonts;
            };
            EditorApplication.update += CheckFont;
        }
        private static bool ValidFont => japaneseFont && japaneseFont.material && japaneseFont.material.mainTexture && japaneseFont.atlasTextures != null
            && japaneseFont.atlasTextures.All(t => t);
        private static void DestroyFont(FontAsset font)
        {
            if (!font) return;
            if (font.material) UnityEngine.Object.DestroyImmediate(font.material);
            foreach (var texture in font.atlasTextures ?? Array.Empty<Texture2D>())
                if (texture) UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(font);
        }
        private static void ReleaseFont()
        {
            DestroyFont(japaneseFont);
            japaneseFont = null;
            fontSearched = false;
            SessionState.EraseInt(FontKey);
            // A package update may have left the previous legacy-font cache alive.
            var legacy = EditorUtility.InstanceIDToObject(SessionState.GetInt(PreferenceKey + ".japanese-font", 0));
            if (legacy) UnityEngine.Object.DestroyImmediate(legacy);
            SessionState.EraseInt(PreferenceKey + ".japanese-font");
        }
        private static void EnsureFont()
        {
            if (ValidFont || (fontSearched && ReferenceEquals(japaneseFont, null))) return;
            var previous = japaneseFont;
            fontSearched = true;
            japaneseFont = null;
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
            var name = new[] { "Yu Gothic UI", "Yu Gothic", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP", "Noto Sans JP" }.FirstOrDefault(installed.Contains);
            if (name != null) japaneseFont = FontAsset.CreateFontAsset(name, "");
            if (japaneseFont)
            {
                japaneseFont.name = "Armature Scale Sync Japanese UI";
                japaneseFont.hideFlags = HideFlags.HideAndDontSave;
                if (japaneseFont.material) japaneseFont.material.hideFlags = HideFlags.HideAndDontSave;
                foreach (var texture in japaneseFont.atlasTextures ?? Array.Empty<Texture2D>())
                    if (texture) texture.hideFlags = HideFlags.HideAndDontSave;
                SessionState.SetInt(FontKey, japaneseFont.GetInstanceID());
            }
            else SessionState.EraseInt(FontKey);
            foreach (var root in fontRoots.ToArray()) SetFont(root);
            DestroyFont(previous);
        }
        private static void SetFont(VisualElement root)
        {
            root.style.unityFont = new StyleFont(StyleKeyword.Null);
            // FontDefinition takes precedence over the inherited legacy Font.
            root.style.unityFontDefinition = Language == "ja-jp" && ValidFont
                ? new StyleFontDefinition(japaneseFont) : new StyleFontDefinition(StyleKeyword.Null);
            root.MarkDirtyRepaint();
        }
        private static void RefreshFonts()
        {
            if (Language == "ja-jp") EnsureFont();
            foreach (var root in fontRoots.ToArray()) SetFont(root);
        }
        private static void CheckFont()
        {
            if (fontRoots.Count > 0 && Language == "ja-jp" && !ValidFont
                && (!fontSearched || !ReferenceEquals(japaneseFont, null))) RefreshFonts();
        }
        private static void AttachFont(AttachToPanelEvent e)
        {
            if (e.target != e.currentTarget || !(e.currentTarget is VisualElement root)) return;
            fontRoots.Add(root);
            if (Language == "ja-jp") EnsureFont();
            SetFont(root);
        }
        private static void DetachFont(DetachFromPanelEvent e)
        {
            if (e.target == e.currentTarget && e.currentTarget is VisualElement root) fontRoots.Remove(root);
        }
        internal static void ApplyFont(VisualElement element)
        {
            element.UnregisterCallback<AttachToPanelEvent>(AttachFont);
            element.UnregisterCallback<DetachFromPanelEvent>(DetachFont);
            element.RegisterCallback<AttachToPanelEvent>(AttachFont);
            element.RegisterCallback<DetachFromPanelEvent>(DetachFont);
            if (element.panel != null) fontRoots.Add(element);
            if (Language == "ja-jp") EnsureFont();
            SetFont(element);
        }
        private static readonly Dictionary<string, string> Japanese = new Dictionary<string, string>
        {
            ["Script"] = "スクリプト",
            ["Transform"] = "Transform（対象）",
            ["Auto Sync"] = "追加同期の自動検出",
            ["Target Kinds"] = "同期対象",
            ["Bindings"] = "バインディング",
            ["Preview Enabled"] = "プレビューを有効化",
            ["Rebase Animation"] = "スケールアニメーション補正",
            ["Diagnostics Enabled"] = "検出ガイドを表示",
            ["Scale Enabled"] = "倍率設定を有効化",
            ["Mode"] = "倍率モード",
            ["Uniform Multiplier"] = "均等倍率",
            ["Vector Multiplier"] = "XYZ倍率",
            ["Uniform"] = "均等（推奨）",
            ["Advanced"] = "上級（XYZ別）",
            ["Enabled"] = "有効",
            ["Disabled"] = "無効",
            ["Kind"] = "対象種別",
            ["Clothing"] = "衣装",
            ["Hair"] = "髪",
            ["Accessories"] = "アクセサリー",
            ["Source"] = "元ボーン",
            ["Target"] = "同期先ボーン",
            ["Binding"] = "バインディング",
            ["Discover independent rigs needing bindings. Existing MA/native inheritance always applies."] = "バインディングが必要な独立リグを検出します。MAと通常の親子関係による継承は常に適用されます。",
            ["Show independent-rig discovery guidance. Advanced mode and correctness warnings are always shown."] = "独立リグの検出ガイドを表示します。上級モードや処理の正確性に関する警告は常に表示されます。",
            ["Language / 言語"] = "言語 / Language",
            ["Language changes apply to Armature Scale Sync only."] = "この言語設定はArmature Scale Syncにのみ適用されます。",
            ["Related objects are no longer available; their source scene may have been closed."] = "関連オブジェクトを参照できません。元のSceneが閉じられた可能性があります。",
            ["Setup and linked components"] = "設定と関連コンポーネント",
            ["Root settings"] = "ルート設定",
            ["Avatar root"] = "アバタールート",
            ["Select"] = "選択",
            ["Select avatar root"] = "アバタールートを選択",
            ["Missing"] = "未設定",
            ["Bone settings ({0}; enabled: {1})"] = "ボーン設定（{0}件・有効{1}件）",
            ["Misplaced root settings"] = "ルート以外に付いているルート設定",
            ["EditorOnly (excluded)"] = "EditorOnly（処理対象外）",
            ["Inactive object (included)"] = "非アクティブオブジェクト（処理対象）",
            ["(avatar root)"] = "（アバタールート）",
            ["Bone settings were found, but Armature Scale Sync is missing from the avatar root. Enabled bone multipliers still apply with default preview/animation behavior and MA/native inheritance; independent-rig bindings and root options require the root component."] = "ボーン設定はありますが、アバタールートにArmature Scale Syncがありません。有効なボーン倍率、既定のプレビュー・アニメーション補正、MAと親子関係の継承は動作します。独立リグのバインディングやルート側の設定にはルートコンポーネントが必要です。",
            ["No Hierarchical Bone Scale settings were found in this avatar. The root component alone does not change scale; add bone settings to the body Armature or bones."] = "このアバター内にHierarchical Bone Scaleがありません。ルートコンポーネントだけでは倍率は変わりません。素体のArmatureまたはボーンにボーン設定を追加してください。",
            ["All bone settings are disabled or excluded as EditorOnly. No hierarchy multiplier is applied."] = "すべてのボーン設定が無効、またはEditorOnlyで処理対象外です。階層への倍率は適用されません。",
            ["Scale declarations affect descendants. Original transforms and assets are preserved during preview and build."] = "倍率設定は子孫へ継承されます。プレビューとビルドでは元のTransformやアセットを変更しません。",
            ["Migrate an existing transform scale…"] = "既存のTransformスケールを移行…",
            ["Inspect processed avatar…"] = "処理済みアバターを確認…",
            ["Select one avatar to inspect its complete sync diagnostics."] = "設定の対応と診断を確認するには、1つの対象を選択してください。",
            ["Avatar-wide diagnostics"] = "アバター全体の診断",
            ["Show affected objects and reasons ({0})"] = "対象オブジェクトと理由を表示（{0}件）",
            ["Related object"] = "関連オブジェクト",
            ["Bone Proxy Match Parent Scale is disabled. This may be intentional for existing accessories. ASS preserves the MA setting; check placement if needed."] = "Bone ProxyのMatch Parent Scaleが無効です。既存アクセサリーでは意図した設定の場合もあります。ASSはMAの設定を保持するため、必要に応じて配置を確認してください。",
            ["Some Bone Proxy placements cannot be reproduced reliably in the live preview. Check their appearance in the processed avatar."] = "一部のBone Proxyの配置はライブプレビューで正確に再現できません。処理済みアバターで見た目を確認してください。",
            ["Hierarchy scaling affects PhysBones, colliders, contacts or constraints. Validate their behavior on the processed avatar."] = "階層の倍率はPhysBone、Collider、Contact、Constraintに影響します。処理済みアバターで動作を確認してください。",
            ["Animator Services has no virtual path for a replaced scale target. Verify that the intervening plugin registered its animation-path replacement."] = "置換された倍率対象にAnimator Servicesの仮想パスがありません。途中のプラグインがアニメーションパスの置換を登録しているか確認してください。",
            ["A localScale curve can override a hierarchy multiplier. Curve rebasing is disabled or this is an immutable marker clip."] = "localScaleカーブが階層の倍率を上書きする可能性があります。カーブ補正が無効、または変更できないマーカークリップです。",
            ["Scale animation values or tangents overflowed. The virtual curve was left unchanged."] = "スケールアニメーションの値または接線がオーバーフローしました。仮想カーブは変更していません。",
            ["Bone Proxy target is unresolved or outside this avatar."] = "Bone Proxyの対象が未解決、またはこのアバターの外にあります。",
            ["Bone Proxy target is inside its own host hierarchy."] = "Bone Proxyの対象が自身の子階層内にあります。",
            ["Bone Proxy live delta requires valid uniform hierarchy multipliers; inspect advanced scale placement on the processed avatar."] = "Bone Proxyのライブ差分には有効な均等倍率が必要です。上級モードの配置は処理済みアバターで確認してください。",
            ["Nested Bone Proxy / Merge Armature placement needs processed-avatar verification."] = "入れ子のBone Proxy／Merge Armatureの配置は処理済みアバターで確認してください。",
            ["Independent host-ancestor scales or constraints make the proxy delta ambiguous; inspect the processed avatar."] = "ホスト側の祖先に独立した倍率やConstraintがあるため、Proxyの差分を確定できません。処理済みアバターで確認してください。",
            ["Bone Proxy's authored parent and target do not establish an equal scale baseline. MA owns that placement; verify it in the processed view."] = "Bone Proxyの配置元の親と対象で倍率の基準が一致していません。配置はMAが行うため、処理済み表示で確認してください。",
            ["The authoring pose does not already represent this MA placement mode. Inspect the processed avatar; ASS does not reproduce MA's placement engine."] = "編集時の姿勢がMAの配置モードの結果と一致していません。処理済みアバターで確認してください。ASSはMAの配置処理を複製しません。",
            ["An intervening plugin removed or ambiguously replaced a configured object. Register replacements with NDMF; no bone-name fallback was applied."] = "途中のプラグインが設定対象を削除、または対応を確定できない形で置換しました。NDMFへ置換を登録してください。ボーン名での推測は行っていません。",
            ["Stop Play Mode before migrating authoring data."] = "設定を移行する前にPlay Modeを停止してください。",
            ["Select a Scene or Prefab instance transform; Prefab assets and Prefab Mode contents are never edited."] = "SceneまたはPrefabインスタンスのTransformを選択してください。PrefabアセットやPrefab Modeの内容は編集しません。",
            ["Enable the existing declaration before migrating."] = "移行する前に既存の倍率設定を有効にしてください。",
            ["Already migrated; no additional transform delta exists."] = "移行済みです。Transformに追加の差分はありません。",
            ["Source and reference scales must be finite with no zero axes."] = "元と基準のスケールは有限値で、0の軸がないことが必要です。",
            ["Migration multiplier overflows or underflows a Unity float."] = "移行倍率がUnityのfloatの範囲を超えるか、小さすぎます。",
            ["Transform already matches the reference scale."] = "Transformはすでに基準スケールと一致しています。",
            ["Explicit migration preserves the effective scale; Undo restores the prior transform and declaration."] = "移行は実効スケールを保持します。Undoで以前のTransformと倍率設定に戻せます。",
            ["Source changed since preview. Recreate the migration plan."] = "確認後に元の設定が変更されました。移行内容を作り直してください。",
            ["Migrate Armature Scale Sync"] = "Armature Scale Syncの移行",
            ["Migrate transform scale"] = "Transformスケールの移行",
            ["Migrate scale declaration"] = "倍率設定の移行",
            ["Migrate scale"] = "スケールの移行",
            ["Review the reference scale and resulting declaration. Only Migrate changes the selected Scene or Prefab instance. Undo restores the entire operation."] = "基準スケールと移行後の倍率設定を確認してください。「移行」を押したときだけ選択中のScene／Prefabインスタンスを変更します。Undoで操作全体を戻せます。",
            ["Reference local scale"] = "基準のローカルスケール",
            ["Migrate (Undo supported)"] = "移行（Undo対応）",
            ["Current local scale: {0}"] = "現在のローカルスケール: {0}",
            ["New local scale: {0}"] = "移行後のローカルスケール: {0}",
            ["New declared multiplier: {0}"] = "移行後の倍率設定: {0}",
            [PrefabModePolicy.SceneOnlyMessage] = "Prefab Modeは設定の編集専用です。見た目のプレビューや処理済み表示の確認は、Prefab Modeを閉じてScene上のアバターインスタンスで行ってください。",
            ["Armature Scale Sync belongs on the avatar root; nested settings were ignored."] = "Armature Scale Syncはアバタールートに付けてください。子階層内のルート設定は無視しました。",
            ["MA Merge Armature target is unresolved; fix MA configuration."] = "MA Merge Armatureの対象が未解決です。MAの設定を修正してください。",
            ["MA exposes conflicting correspondence routes; inspect nested Merge Armature configuration."] = "MAの対応経路が競合しています。入れ子のMerge Armature設定を確認してください。",
            ["HBS on an outfit bone can retain that bone during MA merging. Prefer body HBS and a root binding for independent rigs."] = "衣装ボーンのHBSは、MA統合時にそのボーンを残す場合があります。素体側のHBSと、独立リグ用のルート側バインディングを推奨します。",
            ["Manual binding must resolve both ends inside this avatar."] = "手動バインディングの両端を、このアバター内のオブジェクトに設定してください。",
            ["MA's connected target takes priority over the manual source. Existing MA settings were preserved."] = "MAの接続先を手動の元ボーンより優先します。既存のMA設定は保持しました。",
            ["Category selection filters additional explicit delta sync. MA-merged and native children inherit hierarchy scale regardless of category; use bindings to label independent clothing, hair and accessories."] = "種別の選択は追加の差分同期に適用されます。MA統合済みの対象と通常の子は種別に関係なく倍率を継承します。独立した衣装・髪・アクセサリーの分類にはバインディングを使ってください。",
            ["MA Bone Proxy Match Parent Scale is disabled. Verify MA placement; ASS does not overwrite this setting."] = "MA Bone ProxyのMatch Parent Scaleが無効です。MAの配置を確認してください。ASSはこの設定を上書きしません。",
            ["Several automatic/manual routes reach the same target. Contributor accounting applies each origin once."] = "複数の自動／手動経路が同じ対象に到達しています。倍率の発生元はそれぞれ1回だけ適用します。",
            ["This skinned rig has no known MA, native or explicit scale route. Add source-to-target bone bindings; bone names are not guessed."] = "このスキンドリグには、MA・親子関係・明示指定の倍率経路がありません。元と同期先のボーンをバインディングしてください。ボーン名による推測は行いません。",
            ["Armature Scale Sync preview: {0}"] = "Armature Scale Syncプレビュー: {0}",
            ["Processed avatar"] = "処理済みアバター",
            ["Build a fresh processed view to verify fit, advanced scale, Bone Proxy placement and preview differences. Rebuild after changing settings."] = "処理済み表示を作成して、衣装のフィット・上級倍率・Bone Proxyの配置・プレビューとの差を確認します。設定変更後は再作成してください。",
            ["Build processed view"] = "処理済み表示を作成",
            ["Choose an avatar instance in a Scene."] = "Scene内のアバターインスタンスを選択してください。",
            ["Fresh processed build rendered in an isolated preview scene."] = "独立したプレビューSceneに、新しい処理済みビルドを描画しました。",
            ["Preview requires an authoring instance."] = "プレビューには編集用のインスタンスが必要です。",
            ["The processed preview reported build errors. See the NDMF diagnostics."] = "処理済みプレビューのビルドでエラーが報告されました。NDMFの診断を確認してください。",
            ["Operation failed. Details (original): {0}"] = "処理に失敗しました。詳細（原文）: {0}",
            ["Could not create temporary preview assets."] = "プレビュー用の一時アセットを作成できませんでした。",
            ["Temporary preview asset ownership changed; cleanup was stopped."] = "プレビュー用一時アセットの所有情報が変わったため、削除を中止しました。",
            ["The mapped rigs have different axis frames under nonuniform scale. Local fit multipliers are preserved; exact world deformation parity requires processed-avatar verification."] = "対応するリグの軸方向が非均等倍率の下で異なっています。ローカルのフィット倍率は保持しますが、ワールド空間での変形の一致は処理済みアバターで確認してください。",
            ["Baseline scale multiplied by the declaration is zero or nonfinite. This bone was skipped."] = "基準スケールに倍率を掛けた結果が0または非有限値です。このボーンをスキップしました。",
            ["Nonuniform hierarchy scale creates shear at a rotated descendant. Verify processed vertices, skinning and physics."] = "階層の非均等倍率により、回転した子孫でシアーが生じます。処理後の頂点・スキニング・物理挙動を確認してください。",
            ["Hierarchy scaling affects a PhysBone, collider, contact or constraint. Validate its behavior on the processed avatar."] = "階層の倍率はPhysBone、Collider、Contact、Constraintに影響します。処理済みアバターで動作を確認してください。",
            ["Shared preview requires the supported NDMF 1.15 and MA 1.19 public API families. See the package README for the exact verified stable profile."] = "共有プレビューには対応するNDMF 1.15系とMA 1.19系の公開APIが必要です。検証済みの安定版の組み合わせはパッケージのREADMEを確認してください。",
            ["Bone identity must be unique."] = "ボーンの識別子は一意である必要があります。",
            ["Declaration identity must be unique."] = "倍率設定の識別子は一意である必要があります。",
            ["Declaration bone is outside this hierarchy."] = "倍率設定のボーンがこの階層の外にあります。",
            ["Multiplier must be finite, nonzero and representable as a Unity float."] = "倍率は有限かつ0以外で、Unityのfloatで表現できる値にしてください。",
            ["Advanced nonuniform scale may introduce shear in rotated descendants."] = "上級モードの非均等倍率は、回転した子孫にシアーを生じさせる可能性があります。",
            ["Negative scale can reverse handedness and affect physics or culling."] = "負の倍率は座標系の向きを反転させ、物理挙動やカリングに影響する可能性があります。",
            ["Several routes reference the same source and target; only the highest priority is used."] = "複数の経路が同じ元と同期先を参照しています。最も優先度の高い経路だけを使用します。",
            ["Binding could not be resolved inside this avatar."] = "このアバター内でバインディングを解決できませんでした。",
            ["Several source bones map to this target. Set one explicit binding."] = "複数の元ボーンがこの対象に対応しています。明示的なバインディングを1つ設定してください。",
            ["Parent is outside the supplied hierarchy."] = "親が指定された階層の外にあります。",
            ["Sync dependencies contain a cycle; this binding was skipped."] = "同期の依存関係が循環しています。このバインディングをスキップしました。",
            ["Combined multipliers overflow or underflow a Unity localScale; this local write was skipped."] = "合成倍率がUnityのlocalScaleの範囲を超えるか、小さすぎます。このローカル値の書き込みをスキップしました。",
            ["Hierarchy contains a cycle or depends on one; this branch was skipped."] = "階層が循環しているか、循環する階層に依存しています。この分岐をスキップしました。"
        };

        internal static readonly Localizer Messages = new Localizer("en-US", () => new List<(string, Func<string, string>)>
        {
            ("en-US", key => Lookup(key, false)), ("ja-JP", key => Lookup(key, true))
        });
        private static string Lookup(string key, bool japanese)
        {
            if (key == "ass.title") return "Armature Scale Sync: {0}";
            if (key == "ass.title:description") return "{0}";
            return Japanese.TryGetValue(key, out var value) ? (japanese ? value : key) : null;
        }
        internal static string T(string source) => source != null && Language == "ja-jp" && Japanese.TryGetValue(source, out var value) ? value : source;
        internal static string Format(string source, params object[] values) => string.Format(T(source), values);
        internal static string ErrorMessage(string message)
        {
            foreach (var key in Japanese.Keys)
                if (key.Length > 30 && message.StartsWith(key, StringComparison.Ordinal))
                    return T(key) + message.Substring(key.Length);
            return Format("Operation failed. Details (original): {0}", message);
        }
        internal static PopupField<string> LanguageSelector()
        {
            var selector = new PopupField<string>(T("Language / 言語"),
                new List<string> { "日本語", "English" }, Language == "ja-jp" ? 0 : 1)
            { name = "ass-language", tooltip = T("Language changes apply to Armature Scale Sync only.") };
            selector.RegisterValueChangedCallback(e => Language = e.newValue == "日本語" ? "ja-jp" : "en-us");
            return selector;
        }
    }
}
