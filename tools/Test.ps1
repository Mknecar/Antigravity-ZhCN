#Requires -Version 7.0
#Requires -PSEdition Core
[CmdletBinding()]
param([switch]$LocalApp,[string]$OutputDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(-not $OutputDir){$OutputDir=Join-Path $root 'build/test'}
$null=New-Item -ItemType Directory -Path $OutputDir -Force
$OutputDir=(Resolve-Path -LiteralPath $OutputDir).Path
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$exe=Join-Path $OutputDir 'Check.exe'
$files=@(Get-ChildItem -LiteralPath "$root/src" -Filter '*.cs' -File |Where-Object Name -NotIn 'UI.cs','App.cs','AssemblyInfo.cs','TranslateUI.cs','PanelUI.cs','Glass.cs','ControlReader.cs'|ForEach-Object FullName)
$files+=Join-Path $root 'tests/Checks.cs'
$files+=Join-Path $root 'tests/Transport.cs'
$files+=Join-Path $root 'tests/WindowChecks.cs'
& "$framework/csc.exe" /nologo /warnaserror+ /optimize+ /target:exe /platform:x64 /utf8output /codepage:65001 "/out:$exe" /r:System.Net.Http.dll /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Security.dll "/resource:$root/assets/legacy.tsv,legacy.tsv" "/resource:$root/assets/supplement.tsv,supplement.tsv" @files
if ($LASTEXITCODE -ne 0) { throw '测试代码编译失败' }
$flags=@()
if ($LocalApp) { $flags+='--local-app' }
& $exe @flags
if ($LASTEXITCODE -ne 0) { throw '测试未通过' }
