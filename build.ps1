param([string]$OutputFolder="bin")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System','System.Core','System.Windows.Forms','System.Drawing','System.Security','System.Xaml','System.Web.Extensions','System.Xml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','WPF\System.Speech') | ForEach-Object {"/reference:$fx\$_.dll"}
New-Item -ItemType Directory -Force -Path $OutputFolder | Out-Null
& "$fx\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /platform:x64 /win32icon:Freefall.ico /resource:Panel.xaml,Panel.xaml "/out:$OutputFolder\FreefallDesktop.exe" @refs Panel.cs Engine.cs
if ($LASTEXITCODE) { throw 'Build failed' }
Copy-Item LICENSE,Freefall-LICENSE.txt $OutputFolder -Force
