$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$oldTarget = 'D:\01-study\kaoyan-guardian\run-kaoyan-guardian.cmd'
$newTarget = 'D:\01-study\kaoyan-guardian\publish\KaoyanGuardian.App.exe'
$shell = New-Object -ComObject WScript.Shell

Get-ChildItem $desktop -Filter '*.lnk' | ForEach-Object {
    try {
        $existing = $shell.CreateShortcut($_.FullName)
        if ($existing.TargetPath -eq $oldTarget -or $existing.TargetPath -eq $newTarget) {
            Remove-Item -LiteralPath $_.FullName -Force
        }
    } catch {
    }
}

$shortcut = Join-Path $desktop 'Kaoyan Guardian.lnk'
$link = $shell.CreateShortcut($shortcut)
$link.TargetPath = $newTarget
$link.WorkingDirectory = 'D:\01-study\kaoyan-guardian\publish'
$link.IconLocation = $newTarget
$link.Save()
Write-Output $shortcut
