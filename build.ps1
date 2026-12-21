param([switch]$TestBuild, [string]$OutputPath = 'dist\YouduTodo.exe', [switch]$LowMemory)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$libs = 'WPF\WindowsBase','WPF\PresentationFramework','WPF\PresentationCore','System.Xaml','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.Runtime.WindowsRuntime','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.IO.Compression','System.IO.Compression.FileSystem'
$refs = @($libs | ForEach-Object { "/r:$fx\$_.dll" })
$refs += @('Foundation','Storage','Graphics','Media','Globalization' | ForEach-Object { "/r:$env:SystemRoot\System32\WinMetadata\Windows.$_.winmd" })
if(!(Test-Path dist)){New-Item -ItemType Directory dist | Out-Null}
if(!(Test-Path youdu.ico)){ & .\icon.ps1 }
$out=$OutputPath
if($LowMemory){ $refs+='/define:LOW_MEMORY' }
if($TestBuild){ $refs+='/define:SELFTEST'; $out='YouduTodo.Tests.exe' }
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$out" /win32icon:youdu.ico @refs src\*.cs
if ($LASTEXITCODE) {throw 'Build failed'}
