$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$bin=Join-Path $PSScriptRoot 'Binaries/Win64'
[void][IO.Directory]::CreateDirectory($bin)
$csc=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$src=@('Holdem.cs','HoldemPolicy.cs','HoldemStore.cs') | ForEach-Object {Join-Path $root $_}
& $csc /nologo /optimize+ /codepage:65001 /r:System.Web.Extensions.dll /main:Tellbook.Bridge "/out:$bin/Tellbook.Intelligence.exe" @src (Join-Path $PSScriptRoot 'Bridge/Bridge.cs') (Join-Path $PSScriptRoot 'Bridge/OpponentMemory.cs')
if($LASTEXITCODE){throw 'Intelligence compilation failed.'}
$fontSource=Join-Path $root 'assets/fonts'
if(Test-Path -LiteralPath (Join-Path $fontSource 'GoogleSans-Regular.ttf')){
    $fonts=Join-Path $PSScriptRoot 'Content/Type'
    [void][IO.Directory]::CreateDirectory($fonts)
    foreach($name in 'GoogleSans-Regular.ttf','GoogleSans-Bold.ttf','OFL.txt'){
        Copy-Item -LiteralPath (Join-Path $fontSource $name) -Destination $fonts -Force
    }
}
& $csc /nologo /optimize+ /codepage:65001 /r:System.Web.Extensions.dll /main:Tellbook.HoldemTraining "/out:$bin/Tellbook.Train.exe" @src
if($LASTEXITCODE){throw 'Holdem trainer compilation failed.'}
