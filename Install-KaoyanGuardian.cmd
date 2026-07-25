@echo off
setlocal
set "APP=%~dp0KaoyanGuardian.App.exe"
set "EXT=%~dp0browser-extension"

if not exist "%APP%" (
  echo 未找到 KaoyanGuardian.App.exe。请确认你正在发布包目录内运行本文件。
  pause
  exit /b 1
)

start "" "%APP%"

echo.
echo 已启动考研专注管家。
echo.
echo 浏览器扩展安装步骤：
echo 1. 在 Edge 或 Chrome 的扩展页打开“开发人员模式”。
echo 2. 点击“加载解压缩的扩展”。
echo 3. 选择下面这个文件夹：
echo    %EXT%
echo.
echo 普通 exe 不能静默安装浏览器扩展，必须由用户在浏览器里确认。
echo.
pause
