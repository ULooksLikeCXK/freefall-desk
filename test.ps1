Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /optimize+ /target:exe /platform:x64 /r:System.Security.dll /r:System.Web.Extensions.dll /out:Test.exe Engine.cs Test.cs
if ($LASTEXITCODE) {throw 'Build failed'}
& .\Test.exe
if ($LASTEXITCODE) {throw 'Tests failed'}
