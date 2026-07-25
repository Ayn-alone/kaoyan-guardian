$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$target = 'D:\01-study\kaoyan-guardian\run-kaoyan-guardian.cmd'
$shell = New-Object -ComObject WScript.Shell

Get-ChildItem $desktop -Filter '*.lnk' | ForEach-Object {
    try {
        $existing = $shell.CreateShortcut($_.FullName)
        if ($existing.TargetPath -eq $target) {
            Remove-Item -LiteralPath $_.FullName -Force
        }
    } catch {
    }
}

$shortcut = Join-Path $desktop 'Kaoyan Guardian.lnk'
$link = $shell.CreateShortcut($shortcut)
$link.TargetPath = $target
$link.WorkingDirectory = 'D:\01-study\kaoyan-guardian'
$link.IconLocation = 'C:\Windows\System32\shell32.dll,44'
$link.Save()
Write-Output $shortcut
