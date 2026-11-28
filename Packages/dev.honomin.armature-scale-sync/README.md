# Armature Scale Sync

素体のボーンに設定した倍率を、子ボーンや衣装・髪・アクセサリーへ非破壊で反映する、Modular Avatar／NDMF対応ツールです。衣装側の既存のサイズ調整を保ちながら、必要な倍率差分を同期します。

作者：**honomin3** ／ 配布元：**honomin3's Packages** ／ パッケージID：`dev.honomin.armature-scale-sync`

## 必要な動作環境

- Unity **2022.3.22f1** のVRChatアバタープロジェクト。
- Modular Avatar（MA）**1.19.1以上**。
- NDMF **1.15.1以上**。

### 動作確認済みの組み合わせ

Windows／Unity **2022.3.22f1**／VRChat SDK **3.10.6**／MA **1.19.1**／NDMF **1.15.1**。

必要な最低バージョンと、実際に動作確認したバージョンは別です。将来のすべてのバージョンや、すべてのアバター・外部ツールとの組み合わせを検証済みとはしていません。具体的な非互換が確認された場合は、修正や必要なバージョン制限で対応します。Unityの対応版は[VRChat公式案内](https://creators.vrchat.com/sdk/upgrade/current-unity-version/)も確認してください。

## 導入方法

### VCCから導入する

既存のプロジェクトは変更前にバックアップを作成し、導入先のUnityを閉じてから進めてください。

1. VRChat Creator Companion（VCC）で、SDK3 Avatarsを導入済みのアバタープロジェクトを用意します。
2. MA／NDMFを未導入の場合は、[Modular Avatar公式の導入手順](https://modular-avatar.nadena.dev/ja/docs/intro)に従って通常版を入れます。公式の通常版リポジトリURLは `https://vpm.nadena.dev/vpm.json` です。
3. VCCの **Settings → Packages → Add Repository** を開き、次のURLを入力して **Add** を押します。

   ```text
   https://raw.githubusercontent.com/honomin3/Packages/main/index.json
   ```

4. 配布元が **honomin3's Packages**、パッケージが **Armature Scale Sync** であることを確認し、**I Understand, Add Repository** を押します。
5. **Projects** から導入先の **Manage Project** を開きます。**Armature Scale Sync** の右側の **＋**、または導入したいバージョンを選択してインストールします。
6. Unityを開き、読み込み・コンパイルが完了するまで待ちます。Projectウィンドウの **Packages** にArmature Scale Syncが表示されれば導入完了です。

一覧に表示されない場合は、VCCのリポジトリ一覧や **Selected Repos** で **honomin3's Packages** が有効か確認してください。依存関係が不足する場合は、MAの通常版リポジトリも有効にします。VCCの画面やボタン名は利用中の版で異なる場合があります。[配布元の追加](https://vcc.docs.vrchat.com/guides/community-repositories/)と[プロジェクトへの追加](https://vcc.docs.vrchat.com/vpm/)はVCC公式説明も参照してください。

### ALCOMを使う場合

ALCOMでも同じVPMリポジトリURLを使えます。**パッケージ管理 → VPMリポジトリを追加** から上記のURLを登録し、導入先プロジェクトの管理画面で **Armature Scale Sync** を追加して変更を適用します。MA／NDMFの通常版も導入先に必要です。画面の詳細は[MA公式のALCOM導入手順](https://modular-avatar.nadena.dev/ja/docs/intro)を参照してください。

### 配布ファイルを直接使う場合

[GitHub Releases](https://github.com/honomin3/armature-scale-sync/releases)から対象バージョンのファイルを取得します。通常の導入・更新にはVCC／ALCOMを使用し、同じパッケージを複数の方法で重ねて導入しないでください。

- **UPM用 `.tgz`**：先に対応するMA／NDMFを導入し、Unityの **Window → Package Manager → ＋ → Add package from tarball…** で `.tgz` を選択します。展開は不要です。
- **VPM用 `.zip`**：ZIPを展開し、`package.json` が入ったフォルダーをVCCの **Settings → Packages → User Packages → Add** から登録します。その後、導入先プロジェクトのパッケージ一覧から追加します。ZIPをAssetsへそのまま入れる方式ではありません。[User Packagesの公式説明](https://vcc.docs.vrchat.com/vpm/packages/)も参照してください。

## 基本的な使い方

例として、頭と、その配下の髪・アクセサリーを90％にする手順です。

1. アバターをSceneに配置し、Hierarchyでアバター全体をまとめる一番上のオブジェクトを選びます。
2. Inspectorの **Add Component** で **Armature Scale Sync** を追加します。
3. 素体の `Armature` 内にある `Head` ボーンを選び、**Hierarchical Bone Scale** を追加します。衣装側の同名ボーンではなく、素体側を選んでください。
4. Inspector上部の **言語 / Language** で **日本語** を選択します。
5. **倍率設定を有効化** をオンにし、**倍率モード** を **均等（推奨）**、**均等倍率** を `0.9` にします。`1` が元の大きさ、`1.1` が110％です。
6. Scene上で見た目を確認します。プレビューが無効なら、ルートのプレビュー設定とNDMF PreviewのArmature Scale Syncを有効にします。
7. 必要に応じて、Scene上のInspectorから **処理済みアバターを確認…** を開いて処理済み表示を作成し、Play ModeやSDKビルドでも最終結果を確認します。

同じ手順で、腕・脚・胸・Armatureなどの対象ボーンにも設定できます。通常の編集ではTransformのScaleを直接変更せず、Hierarchical Bone Scaleの倍率を調整します。親と子の両方に設定した倍率は累積します。たとえば親が `1.1`、子が `1.2` なら、その子には両方の倍率が作用します。

### ルートとボーンの設定を確認する

- ルートの **Armature Scale Sync** では、**ボーン設定** を展開すると取り付け先・相対パス・有効／除外状態を確認できます。**選択** で該当ボーンへ移動できます。
- ボーンの **Hierarchical Bone Scale** には **ルート設定** が表示されます。ルート側の設定が不足している場合も、**アバタールートを選択** から追加先を確認できます。
- 検出や選択だけで、コンポーネント・Transform・MA設定を自動変更することはありません。表示は追加・削除・Undo/Redoへ追従します。

| 付いているコンポーネント | 動作 |
| --- | --- |
| ルートと有効なボーン設定 | ボーン倍率と、ルートの同期・プレビュー・アニメーション設定を使用します。 |
| 有効なボーン設定だけ | ルート不足を案内します。倍率とMA／親子関係の継承、既定のプレビュー・アニメーション補正は動きます。独立リグのバインディングにはルート設定が必要です。 |
| ルートだけ、または全ボーン設定が無効／EditorOnly | 有効な倍率設定がないことを案内し、階層倍率は変更しません。 |
| どちらもない | 本ツールによる倍率変更や設定不足の案内は発生しません。 |

## 衣装・髪・アクセサリーの同期

名前や見た目から衣装・髪・アクセサリーを推測する方式ではありません。MAの公開参照と、Transformの親子関係を使って対応を判断します。

| 構成 | 同期方法 |
| --- | --- |
| MA Merge Armatureで素体へ統合する衣装・髪 | 統合後の素体ボーンから倍率を継承します。衣装へ同じ倍率を追加コピーしません。 |
| MA Bone Proxy、ボーンへ直接入れたアクセサリー | MAの配置と通常の親子関係を尊重します。Bone Proxyの設定を本ツールが上書きすることはありません。 |
| 統合されていない独立Armature | ルートの手動バインディングで、素体の元ボーンと同期先のボーンを指定します。 |

独立したリグには、必要な対応ごとに **元ボーン／同期先ボーン** を設定し、**対象種別** を衣装・髪・アクセサリーから選びます。同期先へ不足している倍率差分だけを掛けるため、衣装固有の調整を保ちます。対応を確定できないリグは診断を表示し、同名ボーンだけを根拠に同期しません。

ルートの自動同期・対象種別は追加の差分同期を制御します。親ボーンからすでに継承する子オブジェクトの倍率は、対象種別をオフにしても取り除けません。衣装側へ直接Hierarchical Bone Scaleを付けるとMAのボーン統合に影響する場合があるため、素体側の設定と必要なバインディングを使ってください。

## プレビューと最終確認

| 確認方法 | 用途と動作 |
| --- | --- |
| SceneのNDMFプレビュー | 倍率を編集しながら見た目を確認します。元のTransform・Mesh・AnimationClipは変更しません。 |
| Prefab Mode | 設定編集専用です。開く・数値変更・Undo/Redoでアバターをビルドせず、独自プレビューは表示しません。見た目はPrefab Modeを閉じ、Scene上のインスタンスで確認します。 |
| 処理済みアバターを確認 | ボタンを明示的に操作したときに、複製へNDMFの処理を実行して確認用の表示を作ります。設定変更後は表示を再ビルドしてください。Sceneインスタンスで利用し、Prefab Modeでは利用できません。 |
| Play Mode／SDKビルド | MA・NDMF・他プラグインも含めた最終処理と挙動を確認します。 |

MA Scale Adjusterのメッシュ単位の補正と、本ツールの階層倍率は別の設定です。Bone Proxyの配置基準や、回転と非均等倍率、Constraintなどの構成では、ライブプレビューだけで正確な最終配置を再現できない場合があります。診断に従って処理済み表示も確認してください。

## 警告が表示されたとき

InspectorとNDMFビルドレポートでは、同種のBone Proxy・物理系の案内を件数付きでまとめます。**対象オブジェクトと理由を表示** を展開すると、個別の理由と参照を確認できます。参照元が失われた場合は選択できませんが、対象の情報と理由は残ります。

- **PROXY_SCALE**：Bone ProxyのMatch Parent Scaleが無効です。既存アクセサリーでは意図した設定の場合もあります。配置を確認し、必要なときにMA側の設定を見直してください。
- **PREVIEW_PROXY**：ライブプレビューで配置を保証できない構成です。処理済み表示で確認してください。
- **DYNAMICS**：PhysBone・Collider・Contact・Constraintなどへの影響を確認してください。Play Modeや最終処理の結果で動作を確認します。
- **非均等倍率・シアー・不正値など**：均等倍率へ戻す、対象や対応先を確認するなど、個別の診断に従ってください。重要なエラーや上級モードの注意は集約で隠しません。

**上級（XYZ別）** は軸ごとに異なる倍率を指定できますが、回転した子階層でシアーが発生するなど、構成によって制限があります。通常は均等倍率を使用してください。元から非均等なTransformスケールという理由だけで、上級モードの警告を出すことはありません。

## アニメーションと既存スケールの移行

スケールアニメーションの補正は既定で有効です。ビルド時に元のAnimationClipを変更せず、NDMF上の複製カーブを補正します。補正を無効にした場合や変更できないクリップでは、倍率がアニメーションで上書きされる可能性を案内します。Unity自体が適用しないHumanoidのTransformスケールカーブを、新たに有効化する機能ではありません。

すでにTransformのScaleを直接編集している場合は、Scene上の対象を選び、**既存のTransformスケールを移行…** で基準値と移行結果を確認し、必要な場合だけ移行を実行します。この操作は元のScene／Prefabインスタンスの値を変更し、Undo/Redoに対応します。Prefabアセット・Prefab Mode内・Play中／Play Modeへの移行待ちでは実行できません。

## 言語設定・更新・問い合わせ

**言語 / Language** は、本ツールのInspector・ウィンドウ・診断・新しく出力するログを日本語／英語へ切り替えます。MA／NDMFの言語やアバターの設定は変えません。過去のConsole履歴、UnityのUI、外部ツールの例外文は書き換えません。

VCC／ALCOMで導入した場合は、同じプロジェクトの管理画面から本パッケージのバージョンを更新してください。更新内容は[CHANGELOG](CHANGELOG.md)、配布物は[Releases](https://github.com/honomin3/armature-scale-sync/releases)で確認できます。不具合は[Issues](https://github.com/honomin3/armature-scale-sync/issues)へ、使用バージョン・操作手順・診断コードを添えて報告してください。個人のアバターデータや資格情報を公開する必要はありません。


## ライセンスと制限

[MIT License](LICENSE)。第三者帰属は[NOTICE](NOTICE.md)を参照してください。Modular Avatar・NDMF・Unity・VRChatの公式製品ではありません。SDK・商用アバター・公式ロゴは同梱しません。

通常のプレビューとビルドでは、元のTransform・Prefab・Mesh・AnimationClipを変更しません。上記の明示的な移行操作は例外です。ゲーム内の倍率スライダー、Expression Menu／Parameter、通信処理は生成しません。設定コンポーネントは処理済みビルドから除去されます。

合成Editorテストは、対応依存環境と、プロジェクトの`testables`への本パッケージ追加が必要です。特殊な外部ツール構成、任意のシェーダー面の選択、長時間の性能・メモリ使用量までを保証するものではありません。
