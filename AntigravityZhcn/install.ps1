# Antigravity 中文汉化维护系统一键安装脚本 (PowerShell Edition)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$Host.UI.RawUI.WindowTitle = "Antigravity 中文汉化维护系统安装向导"

Write-Host "========================================================" -ForegroundColor Cyan
Write-Host "  Antigravity 中文汉化自动维护系统 (AntigravityZhcn)" -ForegroundColor Yellow
Write-Host "  一键环境初始化与首次汉化" -ForegroundColor Cyan
Write-Host "========================================================`n" -ForegroundColor Cyan

$CurrentDir = Split-Path -Parent $MyInvocation.MyCommand.Path

# 1. Check Node.js
Write-Host "[1/3] 正在检查 Node.js 运行环境..." -ForegroundColor Cyan
try {
    $nodeVer = node -v
    Write-Host "  -> 检测到 Node.js 版本: $nodeVer" -ForegroundColor Green
} catch {
    Write-Host "  [错误] 未检测到 Node.js，请先安装 Node.js (v18+) 后再运行！" -ForegroundColor Red
    Pause
    exit 1
}

Write-Host "正在安装核心依赖..." -ForegroundColor Cyan
npm install
if ($LASTEXITCODE -ne 0) {
    Write-Host "  [错误] npm 依赖安装失败！" -ForegroundColor Red
    Pause
    exit $LASTEXITCODE
}
Write-Host "  -> 依赖安装完成。`n" -ForegroundColor Green

# 2. Run first-time patch
Write-Host "[2/3] 正在探测本地 Antigravity 客户端并应用中文汉化..." -ForegroundColor Cyan
node "$CurrentDir\updater\index.js" --no-launch
if ($LASTEXITCODE -eq 0) {
    Write-Host "  -> 客户端汉化部署成功！`n" -ForegroundColor Green
} else {
    Write-Host "  [提示] 首次检测完成，若客户端正在运行，重启后将自动生效。`n" -ForegroundColor Yellow
}

# 3. Create Desktop Shortcut
Write-Host "[3/3] 正在生成桌面快捷方式..." -ForegroundColor Cyan
& "$CurrentDir\launcher\create-desktop-shortcut.ps1"
Write-Host "  -> 桌面快捷方式生成完毕。`n" -ForegroundColor Green

Write-Host "========================================================" -ForegroundColor Green
Write-Host "  安装成功！你现在可以通过桌面快捷方式直接使用中文版。" -ForegroundColor Yellow
Write-Host "========================================================`n" -ForegroundColor Green

Pause
