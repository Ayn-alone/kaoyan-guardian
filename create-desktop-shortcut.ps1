$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$shortcut = Join-Path $desktop '考研专注管家.lnk'
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($shortcut)
$link.TargetPath = 'D:\01-study\kaoyan-guardian\run-kaoyan-guardian.cmd'
$link.WorkingDirectory = 'D:\01-study\kaoyan-guardian'
$link.IconLocation = 'C:\Windows\System32\shell32.dll,44'
$link.Save()
Write-Output $shortcut
