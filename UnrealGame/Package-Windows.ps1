param(
    [string]$EngineRoot='D:\Unreal\UE_5.9',
    [string]$OutputDirectory=(Join-Path $PSScriptRoot '../dist/Unreal'),
    [string]$InnoCompiler,
    [string]$CertificateThumbprint,
    [string]$TimestampServer,
    [switch]$GameOnly
)
$ErrorActionPreference='Stop'
$uat=Join-Path $EngineRoot 'Engine/Build/BatchFiles/RunUAT.bat'
if(!(Test-Path -LiteralPath $uat)){throw "Install UE 5.9 or supply -EngineRoot. Missing $uat"}
$info=Get-Content -LiteralPath (Join-Path $EngineRoot 'Engine/Build/Build.version') -Raw | ConvertFrom-Json
if($info.MajorVersion -ne 5 -or $info.MinorVersion -ne 9){throw 'This project targets Unreal Engine 5.9.'}
if(!$GameOnly -and !$InnoCompiler){
    $iscc=Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if($iscc){$InnoCompiler=$iscc.Source}
    else{$InnoCompiler=Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'}
}
if(!$GameOnly -and !(Test-Path -LiteralPath $InnoCompiler)){throw 'Install Inno Setup, supply -InnoCompiler, or use -GameOnly for the standalone game.'}
if($CertificateThumbprint){
    if(!$TimestampServer){throw 'Provide -TimestampServer for timestamped Authenticode signing.'}
    $cert=Get-Item -LiteralPath ("Cert:\CurrentUser\My\"+$CertificateThumbprint)
    if(!$cert.HasPrivateKey){throw 'Signing certificate needs a private key.'}
}
& (Join-Path $PSScriptRoot 'Build-Bridge.ps1')
& python (Join-Path $PSScriptRoot 'Tests/test_bridge.py')
if($LASTEXITCODE){throw 'Local protocol tests failed.'}
$archive=Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) ('build-'+[Guid]::NewGuid().ToString('N'))
& $uat BuildCookRun "-project=$PSScriptRoot/Tellbook.uproject" -targetplatform=Win64 -clientconfig=Shipping -build -cook -stage -pak -prereqs -archive "-archivedirectory=$archive" -unattended -utf8output
if($LASTEXITCODE){throw 'Unreal build or cook failed.'}
$payload=Join-Path $archive 'Windows'
if(!(Test-Path -LiteralPath (Join-Path $payload 'Tellbook.exe'))){throw 'Packaged game launcher missing.'}
$sidecar=Get-ChildItem -LiteralPath $payload -Recurse -Filter Tellbook.Intelligence.exe
if(@($sidecar).Count -ne 1){throw 'Packaged local intelligence missing or duplicated.'}
$destination=Join-Path $archive 'Installer'
function Sign-Checked([string]$Path){
    $sig=Set-AuthenticodeSignature -FilePath $Path -Certificate $cert -TimestampServer $TimestampServer -HashAlgorithm SHA256
    if($sig.Status -ne 'Valid'){throw "Signature verification failed for $Path ($($sig.Status))."}
}
if($CertificateThumbprint){
    foreach($app in (Get-ChildItem -LiteralPath $payload -Recurse -Filter 'Tellbook*.exe')){Sign-Checked $app.FullName}
}
if($GameOnly){
    Write-Output (Join-Path $payload 'Tellbook.exe')
    return
}
& $InnoCompiler "/DGameDir=$payload" "/DOutDir=$destination" (Join-Path $PSScriptRoot 'Installer/Tellbook.iss')
if($LASTEXITCODE){throw 'Installer creation failed.'}
$installer=Join-Path $destination 'Tellbook-Unreal-Setup.exe'
if($CertificateThumbprint){Sign-Checked $installer}
Get-FileHash -LiteralPath $installer -Algorithm SHA256
