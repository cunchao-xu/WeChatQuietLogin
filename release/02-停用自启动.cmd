@echo off
setlocal
chcp 65001 >nul
if not exist "%~dp0WeChatQuietLogin.exe" goto missing
"%~dp0WeChatQuietLogin.exe" --disable
if errorlevel 1 goto failed
echo 已停用辅助工具自启动，微信自身设置保持不变。
timeout /t 4 >nul
exit /b 0
:missing
echo 请完整解压后再双击。未找到同目录下的 WeChatQuietLogin.exe。
pause
exit /b 1
:failed
echo 操作未完成，退出码为 %errorlevel%。
echo 请查看当前目录的 logs\status.log。若没有日志，请确认本目录可写。
echo 6 表示日志不可写，7 表示配置错误，8 表示已有实例正在运行。
pause
exit /b 1
