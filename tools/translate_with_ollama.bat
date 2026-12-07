@echo off
chcp 65001 >nul
cd /d "%~dp0"
rem 使い方: このファイルをダブルクリック、またはコマンドラインで
rem   translate_with_ollama.bat --model mitmul/plamo-2-translate:Q4_K_M
where py >nul 2>nul && (py -3 ollama_translate.py %*) || (python ollama_translate.py %*)
echo.
echo 翻訳が終わったら make_release.bat を実行すると配布用zipに反映されます。
pause
