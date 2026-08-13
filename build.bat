@echo off
rem キー自動入力ツール ビルド用バッチ（ダブルクリックで実行できます）
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
echo.
pause
