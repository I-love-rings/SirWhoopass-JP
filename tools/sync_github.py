#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""GitHub 公開用フォルダ (..\\github) に、公開してよいファイルだけをコピーします。
ゲーム由来の英語原文 (en_strings.json, translation_ja.json の en) は含めません。
先に make_release.py を実行して、配布用フォルダの translation_ja.json を最新にしてください。
"""
import os, shutil

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "github")
PLUGIN = os.path.join(ROOT, "配布用", "BepInEx", "plugins", "SirWhoopassJP")

COPY = [
    (os.path.join(ROOT, "src", "SirWhoopassJP.cs"), "src/SirWhoopassJP.cs"),
    (os.path.join(ROOT, "src", "build_plugin.py"), "src/build_plugin.py"),
    (os.path.join(ROOT, "src", "extract_en_strings.py"), "src/extract_en_strings.py"),
    (os.path.join(HERE, "ollama_translate.py"), "tools/ollama_translate.py"),
    (os.path.join(HERE, "translate_with_ollama.bat"), "tools/translate_with_ollama.bat"),
    (os.path.join(HERE, "make_release.py"), "tools/make_release.py"),
    (os.path.join(HERE, "make_release.bat"), "tools/make_release.bat"),
    (os.path.join(HERE, "sync_github.py"), "tools/sync_github.py"),
    (os.path.join(HERE, "glossary_ja.tsv"), "tools/glossary_ja.tsv"),
    (os.path.join(HERE, "auto_glossary_ja.tsv"), "tools/auto_glossary_ja.tsv"),
    (os.path.join(HERE, "normalize_ja.tsv"), "tools/normalize_ja.tsv"),
    (os.path.join(HERE, "manual_ja.json"), "tools/manual_ja.json"),
    (os.path.join(PLUGIN, "translation_ja.json"), "translation/translation_ja.json"),
    (os.path.join(PLUGIN, "BIZUDPGothic_OFL.txt"), "package/BIZUDPGothic_OFL.txt"),
    (os.path.join(ROOT, "配布用", "日本語化パッチ_README.txt"), "package/日本語化パッチ_README.txt"),
]

for src, rel in COPY:
    dst = os.path.join(OUT, rel)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copy2(src, dst)
    print("コピー:", rel)
# 配布用フォルダ一式 (BepInEx, ビルド済みプラグイン, フォント) を dist/ に複製。
# タグを push すると GitHub Actions がこれを zip にして Release に添付する。
DIST_OUT = os.path.join(OUT, "dist")
if os.path.isdir(DIST_OUT):
    shutil.rmtree(DIST_OUT)
shutil.copytree(os.path.join(ROOT, "配布用"), DIST_OUT)
print("コピー: dist/ (配布用フォルダ一式)")
print("完了:", OUT)
