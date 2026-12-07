@echo off
chcp 65001 >nul
cd /d "%~dp0"
rem ゲームにも直接入れる場合: make_release.bat --install "D:\GOG Galaxy\Games\Sir Whoopass"
where py >nul 2>nul && (py -3 make_release.py %*) || (python make_release.py %*)
pause
