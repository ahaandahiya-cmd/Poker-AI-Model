[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('approve','install')][string]$Action,
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][string]$PublisherThumbprint,
    [string]$Candidate,
    [string]$ModelVersion
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security
$gameDir=Split-Path $PSScriptRoot
if(!$env:TELLBOOK_DATA_DIR){$env:TELLBOOK_DATA_DIR=Join-Path $env:LOCALAPPDATA 'Tellbook/Unreal'}
$pin=($PublisherThumbprint -replace '\s','').ToUpperInvariant()
if($pin -notmatch '^[0-9A-F]{40}$'){throw 'Expected the pinned publisher certificate thumbprint.'}
if($Action -eq 'approve'){
    if(!$Candidate -or $ModelVersion -notmatch '^\d+\.\d+\.\d+$'){throw 'Supply a candidate and a numeric three-part version.'}
    $cert=Get-Item -LiteralPath ("Cert:\CurrentUser\My\"+$pin)
    if(!$cert.HasPrivateKey){throw 'Publisher private key is required for approval.'}
    $bytes=[IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Candidate))
    $tempFile=[IO.Path]::GetTempFileName()
    try{
        [IO.File]::WriteAllBytes($tempFile,$bytes)
        & (Join-Path $gameDir 'Binaries/Win64/Tellbook.Train.exe') evaluate $tempFile
        if($LASTEXITCODE){throw 'Candidate failed the Holdem benchmark gates.'}
    }finally{Remove-Item -LiteralPath $tempFile -Force}
    $manifest=@{protocol=1;game='tellbook-holdem';version=$ModelVersion;model=[Convert]::ToBase64String($bytes)} | ConvertTo-Json -Compress
    $content=[Security.Cryptography.Pkcs.ContentInfo]::new([Text.Encoding]::UTF8.GetBytes($manifest))
    $signed=[Security.Cryptography.Pkcs.SignedCms]::new($content,$false)
    $signer=[Security.Cryptography.Pkcs.CmsSigner]::new($cert)
    $signer.DigestAlgorithm=[Security.Cryptography.Oid]::new('2.16.840.1.101.3.4.2.1')
    $signed.ComputeSignature($signer)
    $file=[IO.File]::Open($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Package),'CreateNew')
    try{$encoded=$signed.Encode();$file.Write($encoded,0,$encoded.Length)}finally{$file.Dispose()}
    return
}
$cms=[Security.Cryptography.Pkcs.SignedCms]::new()
$cms.Decode([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Package)))
$cms.CheckSignature($true)
if($cms.SignerInfos.Count -ne 1 -or $cms.SignerInfos[0].Certificate.Thumbprint -ne $pin){throw 'The signer differs from the configured publisher.'}
$manifest=[Text.Encoding]::UTF8.GetString($cms.ContentInfo.Content) | ConvertFrom-Json
if($manifest.game -ne 'tellbook-holdem' -or $manifest.protocol -ne 1 -or $manifest.version -notmatch '^\d+\.\d+\.\d+$'){throw 'Unknown model manifest.'}
$bytes=[Convert]::FromBase64String($manifest.model)
$model=[Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
if($model.Version -ne 1 -or $null -eq $model.Bias -or [Math]::Abs([double]$model.Bias) -gt .16){throw 'Invalid model payload.'}
[void][IO.Directory]::CreateDirectory($env:TELLBOOK_DATA_DIR)
$active=Join-Path $env:TELLBOOK_DATA_DIR 'holdem-policy.json'
$next=$active+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
try{
    [IO.File]::WriteAllBytes($next,$bytes)
    if(Test-Path -LiteralPath $active){[IO.File]::Replace($next,$active,$active+'.bak')}
    else{[IO.File]::Move($next,$active)}
}finally{if(Test-Path -LiteralPath $next){Remove-Item -LiteralPath $next}}
Write-Output ("Installed approved Holdem model "+$manifest.version)
