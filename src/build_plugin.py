#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""SirWhoopassJP.dll をビルドして 配布用\BepInEx\plugins\SirWhoopassJP に出力します。
Windows 標準の .NET Framework 付属 csc.exe（C# 5）を使うので、Visual Studio や .NET SDK は不要です。
  py -3 build_plugin.py ["ゲームフォルダ"]   （既定: D:\GOG Galaxy\Games\Sir Whoopass）
"""
import os, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
GAME = sys.argv[1] if len(sys.argv) > 1 else r"D:\GOG Galaxy\Games\Sir Whoopass"
MANAGED = os.path.join(GAME, "Sir Whoopass_Data", "Managed")
CORE = os.path.join(ROOT, "配布用", "BepInEx", "core")
OUT = os.path.join(ROOT, "配布用", "BepInEx", "plugins", "SirWhoopassJP", "SirWhoopassJP.dll")
CSC = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

refs = [os.path.join(MANAGED, n + ".dll") for n in (
    "mscorlib System System.Core netstandard Newtonsoft.Json Unity.Addressables Unity.Localization "
    "Unity.ResourceManager Unity.TextMeshPro UnityEngine UnityEngine.CoreModule "
    "UnityEngine.TextCoreFontEngineModule UnityEngine.TextRenderingModule UnityEngine.UI UnityEngine.UIModule").split()]
refs += [os.path.join(CORE, "BepInEx.dll"), os.path.join(CORE, "0Harmony.dll")]
args = ["-nologo", "-nostdlib", "-target:library", "-optimize", "-utf8output", "-nowarn:1701,1702",
        '-out:"%s"' % OUT] + ['-r:"%s"' % r for r in refs] + ['"%s"' % os.path.join(HERE, "SirWhoopassJP.cs")]
rsp = os.path.join(tempfile.gettempdir(), "sirwhoopassjp_build.rsp")
with open(rsp, "w", encoding="utf-8-sig") as f:
    f.write("\n".join(args))
r = subprocess.run([CSC, "-noconfig", "@" + rsp], capture_output=True)
print(r.stdout.decode("utf-8", "replace"))
print("ビルド成功: " + OUT if r.returncode == 0 else "ビルド失敗")
sys.exit(r.returncode)
