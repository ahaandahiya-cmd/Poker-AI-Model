param([Parameter(Mandatory)][string]$BuildDirectory)
$ErrorActionPreference='Stop'
$testRoot=Join-Path ([IO.Path]::GetTempPath()) ('Tellbook-Lifecycle-'+[guid]::NewGuid().ToString('N'))
$bin=Join-Path $testRoot 'app'
$oldData=$env:TELLBOOK_DATA_DIR
$oldPath=$env:Path
$env:TELLBOOK_DATA_DIR=Join-Path $testRoot 'model'
$studio=$null
$previousLocation=(Get-Location).Path
try {
    $setup=Start-Process -FilePath (Join-Path $BuildDirectory 'Tellbook-Setup.exe') -ArgumentList ('--extract "'+$bin+'"') -PassThru -Wait -WindowStyle Hidden
    if ($setup.ExitCode) {throw 'Installer extraction failed.'}
    foreach($name in @('tellbook.exe','Tellbook.Studio.exe','Tellbook.model.xml','quit.cmd')) {
        if((Get-FileHash (Join-Path $bin $name)).Hash -ne (Get-FileHash (Join-Path $BuildDirectory $name)).Hash) {throw "Installer payload differs: $name"}
    }
    $env:Path=$bin+';'+$env:Path
    Set-Location -LiteralPath $testRoot
    Write-Host 'Launching the extracted installer payload through Command Prompt.'
    & cmd.exe /d /c tellbook
    if ($LASTEXITCODE) {throw 'Command Prompt launcher failed.'}
    $studio=Get-Process -Name 'Tellbook.Studio' | Where-Object Path -eq (Join-Path $bin 'Tellbook.Studio.exe') | Select-Object -First 1
    if(!$studio) {throw 'Installed studio missing.'}
    Add-Type -AssemblyName UIAutomationClient
    Add-Type -AssemblyName UIAutomationTypes
    for($i=0;$i -lt 30 -and !$studio.MainWindowHandle.ToInt64();$i++) {Start-Sleep -Milliseconds 150; $studio.Refresh()}
    for($i=0;$i -lt 30;$i++) {
        $studio.Refresh()
        $root=[Windows.Automation.AutomationElement]::FromHandle($studio.MainWindowHandle)
        $elements=$root.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)
        $bet=$elements | Where-Object { $_.Current.Name -like 'Bet 1*' } | Select-Object -First 1
        if($bet){break}
        Start-Sleep -Milliseconds 150
    }
    if(!$bet) {throw ("Installed controls missing. Window "+$studio.MainWindowTitle+"; accessible labels "+(($elements | ForEach-Object {$_.Current.Name}) -join ', '))}
    Add-Type -Name TestButton -Namespace TellbookQA -MemberDefinition '[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern System.IntPtr SendMessage(System.IntPtr window, uint message, System.IntPtr wParam, System.IntPtr lParam);'
    if(!$bet.Current.NativeWindowHandle) {throw 'Bet control has no native window handle.'}
    [void][TellbookQA.TestButton]::SendMessage([IntPtr]$bet.Current.NativeWindowHandle,0xF5,[IntPtr]::Zero,[IntPtr]::Zero)
    $file=Join-Path $env:TELLBOOK_DATA_DIR 'model-v1.xml'
    for($i=0;$i -lt 30;$i++) {Start-Sleep -Milliseconds 150; $before=[xml](Get-Content $file -Raw); if([int]$before.Memory.Hands -gt 0){break}}
    if([int]$before.Memory.Hands -ne 1) {throw 'Installed app did not learn a human hand.'}
    $tableWindow=$studio.MainWindowHandle
    [void][TellbookQA.TestButton]::SendMessage($tableWindow,0x112,[IntPtr]0xF060,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 600
    $studio.Refresh()
    if($studio.HasExited -or $studio.MainWindowTitle -eq 'Tellbook | Poker AI Studio') {throw ('Window close failed. Process exited: '+$studio.HasExited)}
    for($i=0;$i -lt 22;$i++) {
        Start-Sleep -Seconds 1
        $trained=[xml](Get-Content $file -Raw)
        if([long]$trained.Memory.PracticeBatches -gt 0) {break}
    }
    if([long]$trained.Memory.PracticeBatches -le 0 -or [int]$trained.Memory.Base.Iterations -le [int]$before.Memory.Base.Iterations -or [int]$trained.Memory.Hands -ne 1) {throw 'Background training or experience rehearsal failed.'}
    & tellbook
    Start-Sleep -Milliseconds 550
    $studio.Refresh()
    if(!$studio.MainWindowHandle.ToInt64()) {throw 'PowerShell did not reopen the same process.'}
    & cmd.exe /d /c quit
    if($LASTEXITCODE -or !$studio.WaitForExit(3000)) {throw 'Bare quit failed.'}
    if((& tellbook status) -notmatch 'stopped') {throw 'Engine still running.'}
    Write-Host 'Verified installer payload, both shell launchers, a live hand, X-to-background, self-play checkpoints, reopening the same PID and bare quit.'
} finally {
    Set-Location -LiteralPath $previousLocation
    if($studio -and !$studio.HasExited) { & (Join-Path $bin 'tellbook.exe') quit; if(!$studio.WaitForExit(3000)) {$studio.Kill()} }
    $env:TELLBOOK_DATA_DIR=$oldData
    $env:Path=$oldPath
    $resolved=[IO.Path]::GetFullPath($testRoot)
    if([IO.Path]::GetDirectoryName($resolved).TrimEnd('\') -eq ([IO.Path]::GetTempPath()).TrimEnd('\') -and [IO.Path]::GetFileName($resolved) -match '^Tellbook-Lifecycle-[0-9a-f]{32}$' -and (Test-Path -LiteralPath $resolved)) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
