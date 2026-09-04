@echo off
chcp 65001 >nul
title Antigravity 中文汉化维护系统一键安装
echo ========================================================
echo   Antigravity 中文汉化自动维护系统 (AntigravityZhcn)
echo   一键环境初始化与首次汉化
echo ========================================================
echo.

echo [1/3] 正在检查与安装必要依赖...
call npm install
if %errorlevel% neq 0 (
    echo [错误] npm install 失败，请确认系统已安装 Node.js 与 npm！
    pause
    exit /b %errorlevel%
)
echo [OK] 依赖就绪。
echo.

echo [2/3] 正在检测本地 Antigravity 客户端并应用全量中文汉化...
node "%~dp0updater\index.js" --no-launch
if %errorlevel% neq 0 (
    echo [警告] 首次汉化检查未完成，若应用尚未安装或正在运行，请启动后再试。
) else (
    echo [OK] 客户端检测与中文汉化部署成功！
)
echo.

echo [3/3] 正在为当前用户创建桌面快捷方式...
powershell -ExecutionPolicy Bypass -File "%~dp0launcher\create-desktop-shortcut.ps1"
echo [OK] 桌面快捷方式 "Antigravity (中文版)" 创建完成！
echo.

echo ========================================================
echo   恭喜！安装已全部完成！
echo   以后日常只需双击桌面的 "Antigravity (中文版)" 即可启动。
echo ========================================================
echo.
pause
