@echo off
setlocal
title Antigravity 中文启动维护器
set "SCRIPT_DIR=%~dp0"
set "UPDATER_DIR=%SCRIPT_DIR%..\updater"

node "%UPDATER_DIR%\index.js" %*
if %ERRORLEVEL% neq 0 (
  echo [AntigravityZhcn] 启动或维护过程中出现问题，请查看 logs\updater.log
  pause
)