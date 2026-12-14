param([string]$Filter='all',[string]$Game='D:\steam\steamapps\common\Slay the Spire 2')
$ErrorActionPreference='Stop'
if (Get-Process SlayTheSpire2 -ErrorAction Ignore) { throw 'Close Slay the Spire 2 first.' }
$oldFilter=$env:GZR_KZB_CHECK_COMBAT
$oldApp=$env:SteamAppId
Push-Location "$PSScriptRoot\.."
try {
    dotnet build GZR_KZB.csproj -c Release --no-restore "-p:Sts2Dir=$Game" -p:DefineConstants=COMBAT_CHECK -v:q
    if ($LASTEXITCODE) { throw 'Build failed' }
    $log = Join-Path (Get-Location) ("obj\combat-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
    Write-Output $log
    $env:GZR_KZB_CHECK_COMBAT=$Filter
    $env:SteamAppId='2868840'
    $p=Start-Process -PassThru -WorkingDirectory $Game -FilePath "$Game\SlayTheSpire2.exe" -ArgumentList "--headless --audio-driver Dummy --max-fps 30 --quit-after 1150 --log-file `"$log`""
    if (!$p.WaitForExit(210000)) { $p.Kill(); $p.WaitForExit(); throw "Timeout: $log" }
    $result = Select-String -LiteralPath $log -SimpleMatch '[CombatCheck]'
    $result.Line
    if ($p.ExitCode -or !($result.Line -match '\[CombatCheck\] PASS')) { throw 'Combat check failed' }
} finally {
    $env:GZR_KZB_CHECK_COMBAT=$oldFilter
    $env:SteamAppId=$oldApp
    dotnet build GZR_KZB.csproj -c Release --no-restore "-p:Sts2Dir=$Game" -v:q
    Pop-Location
    if ($LASTEXITCODE) { throw 'Release rebuild failed' }
}
