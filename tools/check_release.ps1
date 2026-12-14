param([string]$Python='python',[string]$Game='D:\steam\steamapps\common\Slay the Spire 2')
$ErrorActionPreference='Stop'
if (Get-Process SlayTheSpire2 -ErrorAction Ignore) { throw 'Close Slay the Spire 2 first.' }
Push-Location "$PSScriptRoot\.."
try {
    $log = Join-Path (Get-Location) ("obj\check-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
    $dest = Join-Path $Game 'mods\GZR_KZB'
    & $Python -X utf8 -B tools/verify_canon.py
    if ($LASTEXITCODE) { throw 'Canon check failed' }
    dotnet build GZR_KZB.csproj -c Release --no-restore "-p:Sts2Dir=$Game"
    if ($LASTEXITCODE) { throw 'Build failed' }
    $names = & $Python -X utf8 -B tools/verify_paths.py --names --deployed $dest
    if ($LASTEXITCODE -or !$names) { throw 'Missing files' }
    Write-Output $log
    $env:GZR_KZB_CHECK_CARDS=$names
    $env:GZR_KZB_CHECK_POWERS= & $Python -X utf8 -B tools/verify_lineages.py --powers --deployed $dest
    if ($LASTEXITCODE -or !$env:GZR_KZB_CHECK_POWERS) { throw 'Lineage check failed' }
    $env:SteamAppId='2868840'
    $gameProcess=Start-Process -PassThru -WorkingDirectory $Game -FilePath "$Game\SlayTheSpire2.exe" -ArgumentList "--headless --audio-driver Dummy --max-fps 30 --quit-after 1150 --log-file `"$log`""
    $gameProcess.WaitForExit()
    if ($gameProcess.ExitCode) { throw "Game exited: $($gameProcess.ExitCode)" }
    foreach ($test in 'verify_paths','verify_year_beast','verify_lineages') {
        & $Python -X utf8 -B "tools/$test.py" --deployed $dest --log $log
        if ($LASTEXITCODE) { throw "Failed: $test" }
    }
} finally { Pop-Location }
