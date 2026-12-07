# Sir Whoopass: Immortal Death 日本語化パッチ

[Sir Whoopass™: Immortal Death](https://www.gog.com/game/sir_whoopass_immortal_death)（Windows版）のメニュー・会話・アイテム名・クエストなどを日本語で表示できるようにする非公式パッチです。

ゲーム内の **設定 → ゲームプレイ → Language** に「日本語」が追加され、英語と切り替えられます。日本語フォントは BIZ UDPゴシック を使用しています。

## 使い方

1. [Releases](../../releases) から `SirWhoopass_JP_Patch_v1.0.1.zip` などの zip をダウンロードして展開
2. 中身（`BepInEx` フォルダ、`winhttp.dll`、`doorstop_config.ini` など）をすべてゲームフォルダ（`Sir Whoopass.exe` がある場所）にコピー
   - 例: `D:\GOG Galaxy\Games\Sir Whoopass\`
3. ゲームを起動し、設定 → Gameplay → Language で「日本語」を選択

初回起動時は BepInEx の準備で起動が少し遅くなります。

### 元に戻す

ゲームフォルダから `winhttp.dll` / `doorstop_config.ini` / `.doorstop_version` / `changelog.txt` / `BepInEx` フォルダを削除してください。ゲームのファイルは書き換えていません。

## しくみ

- [BepInEx 5](https://github.com/BepInEx/BepInEx) のプラグイン（`SirWhoopassJP.dll`）が、ゲーム起動時に Unity Localization へ日本語ロケールと文字列テーブルを追加します。
- 日本語選択時は BIZ UDPゴシック から TextMeshPro の動的フォントを作り、フォールバックに登録して日本語を表示します。
- 翻訳は `translation/translation_ja.json`（キーと日本語訳のみ）です。ゲーム中に **F10** キーで再読み込みできます。
- **ゲームのデータ（英語原文・画像・フォントなど）はこのリポジトリにも配布ファイルにも含まれていません。**

## 翻訳の作り方

翻訳はローカル LLM（[Ollama](https://ollama.com/) + `mitmul/plamo-2-translate:Q4_K_M`）で下訳し、用語集と手動訳で表記を統一しています。

1. `src/extract_en_strings.py` でお手持ちのゲームから英語原文を抽出（`tools/en_strings.json`、要 UnityPy）
2. `tools/translate_with_ollama.bat`（`ollama_translate.py`）で翻訳
   - 固有名詞を先に訳して用語集に登録 → 本文翻訳時に用語を保護して同じ訳語に統一
   - `normalize_ja.tsv` の後処理ルールを適用し、表記揺れレポートを出力
3. `tools/make_release.py` で配布用フォルダに反映して zip を作成

| ファイル | 内容 |
|---|---|
| `src/SirWhoopassJP.cs` | BepInEx プラグイン本体（ロケール追加、文字列テーブル生成、フォント、ウィンドウモード表示の修正） |
| `src/build_plugin.py` | プラグインのビルド（.NET Framework の csc を使用、ゲームの `Managed` フォルダを参照） |
| `src/extract_en_strings.py` | ゲームのローカライズバンドルから英語原文を抽出 |
| `tools/ollama_translate.py` | Ollama による翻訳・用語統一・後処理 |
| `tools/glossary_ja.tsv` | 手動用語集（最優先） |
| `tools/auto_glossary_ja.tsv` | 自動生成した用語集 |
| `tools/manual_ja.json` | キー単位の手動訳（常に優先） |
| `tools/normalize_ja.tsv` | 訳文の後処理ルール（正規表現） |
| `translation/translation_ja.json` | 完成した翻訳データ |
| `package/` | 配布 zip に同梱する説明書、フォントのライセンス、Release の説明文 |
| `dist/` | 配布 zip の中身（BepInEx、ビルド済みプラグイン、フォント） |

## リリース

`v*` のタグを push すると GitHub Actions（`.github/workflows/release.yml`）が `dist/` を zip にして Release を作成・添付します。プラグインのビルドにはゲーム本体の DLL が必要なため、ビルドは手元で行い、`tools/sync_github.py` で `dist/` を更新してからコミットします。

## 注意

- 非公式パッチです。自己責任でご利用ください。
- GOG 版で確認しています。Steam 版も同じ Unity 構成であれば動作する見込みです。
- ゲームのアップデートで文字列が追加・変更された場合、その部分は英語で表示されます。

## ライセンス

- ソースコード・翻訳データ: MIT License（`LICENSE`）
- BIZ UDPゴシック: © Morisawa Inc., SIL Open Font License 1.1（`package/BIZUDPGothic_OFL.txt`）
- BepInEx: MIT License
- Sir Whoopass は Atomic Elbow の作品です。本パッチは開発元・販売元とは無関係です。
