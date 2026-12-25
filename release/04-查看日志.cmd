@echo off
setlocal
chcp 65001 >nul
if not exist "%~dp0logs\status.log" (
    echo 还没有日志。请先双击 03-只检测不点击.cmd。
    pause
    exit /b 1
)
start "" "%SystemRoot%\System32\notepad.exe" "%~dp0logs\status.log"
