@echo off
setlocal
set EDGE=C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe
set EXT=D:\01-study\kaoyan-guardian\browser-extension
if not exist "%EDGE%" (
  echo Edge was not found at "%EDGE%".
  pause
  exit /b 1
)
if not exist "%EXT%\manifest.json" (
  echo Extension manifest was not found at "%EXT%\manifest.json".
  pause
  exit /b 1
)
start "" "%EDGE%" --load-extension="%EXT%" edge://extensions
