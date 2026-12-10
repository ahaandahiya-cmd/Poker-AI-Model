param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$common = @('/nologo','/optimize+','/codepage:65001','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.dll','/r:System.Web.Extensions.dll')
$engine = @('Kuhn.cs','Learning.cs','Group.cs')
$studio = $engine + @('Art.cs','Match.cs','TableWindow.cs','RoomsView.cs','RoomNetwork.cs','Runtime.cs','Program.cs','Community.cs','StudioSettings.cs','Coach.cs')
function Compile([string[]]$Options) {
    $flags = @($Options | Where-Object { $_.StartsWith('/') })
    $files = @($Options | Where-Object { !$_.StartsWith('/') })
    & $compiler @common @flags $versionFile @files
    if ($LASTEXITCODE) { throw "Compiler failed ($LASTEXITCODE)" }
}
$version = (Get-Content -LiteralPath 'VERSION' -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') {throw 'Invalid version'}
$out = Join-Path $PSScriptRoot 'dist'
[void][IO.Directory]::CreateDirectory($out)
$versionFile=Join-Path $out 'VersionInfo.cs'
[IO.File]::WriteAllText($versionFile,('[assembly:System.Reflection.AssemblyVersion("'+$version+'.0")]'))
Compile ($studio + @('/target:winexe','/win32icon:Tellbook.ico',"/out:$out\Tellbook.Studio.exe"))
Compile (@('/target:exe','/win32icon:Tellbook.ico',"/out:$out\tellbook.exe",'Runtime.cs','Launcher.cs','Community.cs','Match.cs') + $engine)
Compile ($engine + @('/target:exe',"/out:$out\Seed.exe",'Seed.cs'))
& "$out\Seed.exe" "$out\Tellbook.model.xml"
if ($LASTEXITCODE) {throw 'Model training failed'}
Copy-Item -LiteralPath 'LICENSE' -Destination $out -Force
Copy-Item -LiteralPath 'quit.cmd' -Destination $out -Force
$resources = @('tellbook.exe','Tellbook.Studio.exe','Tellbook.model.xml','quit.cmd','LICENSE') | ForEach-Object {"/resource:$out\$_,$_"}
Compile (@('/target:winexe','/win32icon:Tellbook.ico',"/out:$out\Tellbook-Setup.exe",'Setup.cs','Runtime.cs') + $resources)
if ($Test) {
    Compile ($studio + @('/target:exe','/main:Tellbook.Verification',"/out:$out\Verification.exe",'Verification.cs','RoomTests.cs','Setup.cs','CommercialTests.cs'))
    & "$out\Verification.exe"
    if ($LASTEXITCODE) {throw 'Verification failed'}
    & "$PSScriptRoot\verify-runtime.ps1" -BuildDirectory $out
}
Write-Host "Installer built at $out\Tellbook-Setup.exe"
