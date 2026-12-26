#Requires -Version 7.0
#Requires -PSEdition Core
[CmdletBinding()]
param([string]$OutputDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(-not $OutputDir){$OutputDir=Join-Path $root 'build'}
$null=New-Item -ItemType Directory -Path $OutputDir -Force
$OutputDir=(Resolve-Path -LiteralPath $OutputDir).Path
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System.Windows.Forms.dll','System.Drawing.dll','System.Security.dll',"$fx/WPF/UIAutomationClient.dll","$fx/WPF/UIAutomationTypes.dll",'System.Xaml.dll','System.Net.Http.dll','System.Runtime.Serialization.dll','System.IO.Compression.dll','System.Xml.dll',
    "$fx/WPF/WindowsBase.dll","$fx/WPF/PresentationCore.dll","$fx/WPF/PresentationFramework.dll")|ForEach-Object {"/r:$_"}
$files=@(Get-ChildItem -LiteralPath "$root/src" -Filter '*.cs' -File|ForEach-Object FullName)
$spec=@('/nologo','/platform:x64','/optimize+','/warnaserror+','/utf8output','/codepage:65001',
        "/resource:$root/assets/legacy.tsv,legacy.tsv","/resource:$root/assets/supplement.tsv,supplement.tsv","/resource:$root/src/Window.xaml,Window.xaml",
        "/win32icon:$root/assets/YiBan.ico","/win32manifest:$root/assets/app.manifest")
$spec+='/target:winexe','/main:Yiban.App'
$target=Join-Path $OutputDir 'Antigravity-ZhCN.exe'
& "$fx/csc.exe" @spec @refs "/out:$target" @files
if($LASTEXITCODE -ne 0){throw '中文补全编译失败。'}
Write-Output $target
