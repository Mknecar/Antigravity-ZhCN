#Requires -Version 7.0
#Requires -PSEdition Core
[CmdletBinding()]
param([string]$OutputDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(-not $OutputDir){$OutputDir=Join-Path $root 'build/sample'}
$null=New-Item -ItemType Directory -Path $OutputDir -Force
$OutputDir=(Resolve-Path -LiteralPath $OutputDir).Path
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$files=@(Get-ChildItem -LiteralPath "$root/src" -Filter '*.cs' -File |Where-Object Name -NotIn 'UI.cs','App.cs','TranslateUI.cs','PanelUI.cs','Glass.cs','ControlReader.cs'|ForEach-Object FullName)
$files+=Join-Path $root 'tests/Sample.cs'
$exe=Join-Path $OutputDir 'Sample.exe'
& "$fx/csc.exe" /nologo /target:exe /platform:x64 /warnaserror+ /optimize+ /utf8output /codepage:65001 "/out:$exe" /r:System.Net.Http.dll /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Security.dll "/resource:$root/assets/legacy.tsv,legacy.tsv" "/resource:$root/assets/supplement.tsv,supplement.tsv" @files
if($LASTEXITCODE -ne 0){throw '示例代码编译失败'}
& $exe "$OutputDir/layer.png"
if($LASTEXITCODE -ne 0){throw '离屏示例生成失败'}
Write-Output "$OutputDir/layer.png"
