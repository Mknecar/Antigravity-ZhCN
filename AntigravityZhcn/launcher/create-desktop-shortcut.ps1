$WshShell = New-Object -ComObject WScript.Shell
$DesktopPath = [System.Environment]::GetFolderPath('Desktop')
$ShortcutPath = Join-Path $DesktopPath "Antigravity-CN.lnk"

$BaseDir = "$env:LOCALAPPDATA\AntigravityZhcn"
$VbsLauncher = Join-Path $BaseDir "launcher\AntigravityLauncher.vbs"
$ExeTarget = "$env:LOCALAPPDATA\Programs\antigravity\Antigravity.exe"

$Shortcut = $WshShell.CreateShortcut($ShortcutPath)
$Shortcut.TargetPath = "wscript.exe"
$Shortcut.Arguments = "`"$VbsLauncher`""
$Shortcut.WorkingDirectory = "$BaseDir"
$Shortcut.Description = "Antigravity Chinese Edition (Auto-Maintenance)"
if (Test-Path $ExeTarget) {
    $Shortcut.IconLocation = "$ExeTarget,0"
}
$Shortcut.Save()
Write-Host "[AntigravityZhcn] Desktop Shortcut created successfully: $ShortcutPath" -ForegroundColor Green