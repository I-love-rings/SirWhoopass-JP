Sir Whoopass™: Immortal Death 非公式日本語化パッチ v1.0.1
==========================================================

■ 対応
  Windows版（GOG版で確認したファイル構成に基づき作成。Steam版も同じUnity構成なら動作する見込み）

■ インストール
  1. このフォルダの中身（BepInEx フォルダ、winhttp.dll、doorstop_config.ini など）を
     すべてゲームフォルダ（Sir Whoopass.exe がある場所）にコピーします。
       例: D:\GOG Galaxy\Games\Sir Whoopass\
  2. ゲームを起動し、設定 → Gameplay → Language で「日本語」を選択します。
     ※ 初回起動時は BepInEx の準備で起動が少し遅くなります。

■ アンインストール
  ゲームフォルダから以下を削除してください。
    winhttp.dll / doorstop_config.ini / .doorstop_version / changelog.txt / BepInEx フォルダ
  （Language を日本語のまま削除した場合は、次回起動時に既定の言語に戻ります）

■ 内容
  - Language の選択肢に「日本語」を追加します（ゲームファイルは書き換えません）。
  - 日本語選択時、BIZ UDPGothic フォントで日本語を表示します。
  - 翻訳文は BepInEx\plugins\SirWhoopassJP\translation_ja.json に入っています。
    未訳の項目は英語で表示されます。
  - 翻訳を編集した場合、ゲーム中に F10 キーで再読み込みできます。

■ 既知の制限
  - 画像として描かれた文字、ローカライズ機能を通らない一部の表示は英語のままです。
  - ゲームのアップデートで文字列が追加・変更された場合、その部分は英語で表示されます。

■ 使用ソフト・ライセンス
  - BepInEx 5.4.23.2 (MIT License) https://github.com/BepInEx/BepInEx
    ライセンス全文: BepInEx\BepInEx_LICENSE.txt
  - BIZ UDPGothic (SIL Open Font License 1.1) © Morisawa Inc.
    ライセンス全文: BepInEx\plugins\SirWhoopassJP\BIZUDPGothic_OFL.txt
  - 本パッチは非公式のファン翻訳です。開発元・販売元とは関係ありません。
    本パッチの使用により生じた問題について作者は責任を負いません。

■ 更新履歴
  v1.0.1  起動時にプラグインの初期化が失敗し、日本語を選ぶと文字が消える不具合を修正
          言語一覧の「日本語」が「日本□」と表示される不具合を修正
          起動直後の画面（タイトル・設定の項目名など）が英語のまま残る不具合を修正
          ウィンドウモードの表示が選んだモードと入れ替わるゲーム側の不具合を修正
  v1.0.0  初版
