# Antigravity 中文自动化维护启动器
$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$UpdaterEntry = Join-Path (Split-Path -Parent $ScriptDir) "updater\index.js"

Write-Host "[AntigravityZhcn] 正在检查客户端版本与汉化状态..." -ForegroundColor Cyan
& node "$UpdaterEntry" $args
if ($LASTEXITCODE -ne 0) {
    Write-Host "[AntigravityZhcn] 执行异常，请查看 logs/updater.log" -ForegroundColor Red
    Read-Host "按 Enter 键继续..."
}