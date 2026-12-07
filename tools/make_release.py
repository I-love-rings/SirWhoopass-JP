#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""翻訳ファイルを配布用フォルダに反映し、配布用zipを作り直します。
  python make_release.py                       # zip作成
  python make_release.py --install "D:\\GOG Galaxy\\Games\\Sir Whoopass"   # ゲームへ直接インストールもする
"""
import argparse, json, os, shutil, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DIST = os.path.join(ROOT, "配布用")
PLUGIN = os.path.join(DIST, "BepInEx", "plugins", "SirWhoopassJP")
VERSION = "1.0.1"

ap = argparse.ArgumentParser()
ap.add_argument("--install", help="ゲームフォルダ（Sir Whoopass.exe のある場所）")
ap.add_argument("--version", default=VERSION)
a = ap.parse_args()

src = os.path.join(HERE, "translation_ja.json")
if os.path.exists(src):
    data = json.load(open(src, encoding="utf-8"))
    done = sum(1 for r in data if r.get("ja"))
    # 配布物にはゲームの英語原文を含めない（プラグインは id/key/ja だけを使う）
    slim = [{"id": r.get("id"), "key": r.get("key"), "ja": r.get("ja", "")} for r in data if r.get("ja")]
    with open(os.path.join(PLUGIN, "translation_ja.json"), "w", encoding="utf-8") as f:
        json.dump(slim, f, ensure_ascii=False, indent=1)
    print("翻訳ファイルを反映: %d/%d 件" % (done, len(data)))

zpath = os.path.join(ROOT, "SirWhoopass_JP_Patch_v%s.zip" % a.version)
with zipfile.ZipFile(zpath, "w", zipfile.ZIP_DEFLATED) as z:
    for base, _, files in os.walk(DIST):
        for f in files:
            full = os.path.join(base, f)
            z.write(full, os.path.relpath(full, DIST))
print("作成:", zpath)

if a.install:
    if not os.path.exists(os.path.join(a.install, "Sir Whoopass.exe")):
        raise SystemExit("ゲームフォルダが違うようです: " + a.install)
    for base, _, files in os.walk(DIST):
        for f in files:
            full = os.path.join(base, f)
            dst = os.path.join(a.install, os.path.relpath(full, DIST))
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copy2(full, dst)
    print("インストール完了:", a.install)
