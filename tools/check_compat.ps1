param(
    [switch]$Combat,
    [ValidateSet('crown','seal','arts','court','moves','realm','road','tempo','wolves','comfort','soul','canon','feast','renewal','exhaust','marks','all','balance','soului','act4','future','voice','time','duke','party','slaves','refine','refinecamp','refineevents','refinepool','refinemoves','refinepaths','refineroad','opening','openplay','openroad','rule','theft','wind','earth','bone','metal','luck','roots','taste','foodoffers','light','lightmoves','retinue','retinuebook','soulgrowth','human','humanroute','ascend','furnace','opportunity','market','pace','tribulation','parentcards','qi','qimoves','qiarts','qifruit','qigu','qilegacy','qiitems','qiduke','sanqi','wilda','wildb','journey','trails','trade')][string[]]$CombatOnly,
    [string]$Game='D:\steam\steamapps\common\Slay the Spire 2',
    [string]$Workshop='D:\steam\steamapps\workshop\content\2868840',
    [string]$Python='python',
    [switch]$IncludeRoutes,
    [ValidateSet('before','after')][string]$QuickSl,
    [switch]$Things,
    [switch]$ParentPicker,
    [switch]$ReportCases
)
# Run the real loader in a disposable game copy. Never switch Workshop mods or
# player settings. Only the per-case logs under obj/ survive the test.
$ErrorActionPreference='Stop'
if ($ParentPicker -and ($Combat -or $CombatOnly -or $IncludeRoutes -or $Things -or $QuickSl)) { throw 'Run -ParentPicker separately.' }
if ($IncludeRoutes -and (!$Combat -or $CombatOnly)) { throw '-IncludeRoutes requires -Combat without -CombatOnly.' }
if ($QuickSl -and ($CombatOnly.Count -ne 1 -or $CombatOnly[0] -ne 'act4')) { throw 'Use -QuickSl before|after only with -CombatOnly act4.' }
if ($QuickSl) {
    $slPath=Join-Path $Workshop '3747626826\QuickSlAndRerollStart'
    if (!(Test-Path -LiteralPath "$slPath\QuickSlAndRerollStart.json" -PathType Leaf)) { throw 'QuickSL Workshop 3747626826 missing; no automatic subscriptions.' }
}
if ($Things) {
    if (!$CombatOnly -or @($CombatOnly | Where-Object { $_ -notin 'retinue','slaves' }).Count) { throw 'Use -Things only with -CombatOnly retinue,slaves.' }
    $thingsPath=Join-Path $Workshop '3747607944'
    if (!(Test-Path -LiteralPath "$thingsPath\STS2_Things.json" -PathType Leaf)) { throw 'STS2_Things Workshop 3747607944 missing; no automatic subscriptions.' }
}
if (Get-Process SlayTheSpire2 -ErrorAction Ignore) { throw 'Close Slay the Spire 2 first.' }
$root=(Resolve-Path "$PSScriptRoot\..").Path
$run=[guid]::NewGuid().ToString('N').Substring(0,10)
$stage="$root\obj\compat-$run"
$client=Get-Random -Minimum 1000000000 -Maximum 2000000000
$accountDir="$env:APPDATA\SlayTheSpire2\default\$client"
if ((Test-Path -LiteralPath $accountDir) -or (Test-Path -LiteralPath $stage)) { throw 'Test path already in use' }
$createdStage=$createdProfile=$null
$dest="$stage\mods\GZR_KZB"
$oldCards=$env:GZR_KZB_CHECK_CARDS
$oldPowers=$env:GZR_KZB_CHECK_POWERS
$oldCombat=$env:GZR_KZB_CHECK_COMBAT
$oldThings=$env:GZR_KZB_TEST_THINGS

function Build-Expansion([switch]$WithTests, [switch]$WithPicker) {
    $flags=@()
    if ($WithPicker) { $flags += @('-p:PickerCheck=true','-p:LocalRestart=true') }
    if ($WithTests) { $flags += '-p:DefineConstants=COMBAT_CHECK' }
    dotnet build GZR_KZB.csproj -c Release --no-restore "-p:Sts2Dir=$Game" "-p:WorkshopDir=$Workshop" "-p:ModDeployDir=$dest" -v:q @flags
    if ($LASTEXITCODE) { throw 'Build failed' }
}

function Test-Load([string]$Parent, [switch]$First, [string]$Filter='', [switch]$Cards, [string]$Language='zhs', [switch]$Only) {
    $ids=@('GuZhenRen','MyGuZhenRen')
    if ($Only) { $ids=@($Parent) }
    if ($First) { $ids=@('GZR_KZB')+$ids } else { $ids+='GZR_KZB' }
    if ($QuickSl -eq 'before') { $ids=@('QuickSlAndRerollStart')+$ids }
    if ($QuickSl -eq 'after') { $ids+='QuickSlAndRerollStart' }
    if ($Things) { $ids+='STS2_Things' }
    $list=foreach ($id in @('STS2-RitsuLib')+$ids) {
        $enabled=$id -in @('GZR_KZB','STS2-RitsuLib','QuickSlAndRerollStart','STS2_Things',$Parent) -or $Parent -eq 'both'
        @{id=$id; source='mods_directory'; is_enabled=$enabled}
    }
    $settings=@{schema_version=8; language=$Language; skip_intro_logo=$true; mod_settings=@{mods_enabled=$true; mod_list=$list}}
    # No user is present to dismiss the first-run disclaimer in headless loader checks.
    if (!$Filter -and !$ParentPicker) { $settings.seen_ea_disclaimer=$true }
    # Only seed the first launch. Further launches must read what the game actually saved.
    if (!$ParentPicker -or $Parent -eq 'both') {
        $settings | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath "$accountDir\settings.save" -Encoding Ascii
    }
    if ($QuickSl) { $Filter='quicksl' }
    $env:GZR_KZB_CHECK_COMBAT=$Filter
    $env:GZR_KZB_TEST_THINGS=if ($Things) { '1' } else { $null }
    $env:GZR_KZB_CHECK_CARDS=if ($Cards) { $names } else { $null }
    $env:GZR_KZB_CHECK_POWERS=if ($Cards) { $powers } else { $null }
    $frames=if ($Filter -in 'openroad','quicksl') { 5400 } elseif ($Filter) { 1500 } elseif ($Cards -or $ParentPicker) { 280 } else { 120 }
    $case=if ($Only) { 'only' } elseif ($Filter) { $Filter } elseif ($First) { 'extension-first' } else { 'parent-first' }
    $log="$stage-$Parent-$case.log"
    Write-Output $log
    $p=Start-Process -FilePath "$stage\SlayTheSpire2.exe" -WorkingDirectory $stage -PassThru -ArgumentList "--headless --audio-driver Dummy --force-steam off --clientId $client --max-fps 60 --quit-after $frames --log-file `"$log`""
    if (!$p.WaitForExit(150000)) { $p.Kill(); $p.WaitForExit(); throw "Timeout: $log" }
    $lines=(Select-String -LiteralPath $log -Pattern 'Steam initialization skipped|Finished mod initialization|\[ERROR\]|\[CombatCheck\]|\[GZR_KZB\] (Selected |.*Enable exactly one|Parent conflict popup|\[Content\])').Line
    if ($p.ExitCode -or !($lines -match 'Steam initialization skipped') -or ($lines -match '\[ERROR\].*GZR_KZB')) {
        $offline = [bool]($lines -match 'Steam initialization skipped')
        $entered = [bool]($lines -match '\[CombatCheck\] player')
        throw "Startup failed: exit=$($p.ExitCode), offline=$offline, playerSetup=$entered; $log"
    }
    $notices=@($lines -match '\[GZR_KZB\] Parent conflict popup shown')
    if ($ParentPicker -and !(Select-String -LiteralPath $log -SimpleMatch "[ParentPickerCheck] PASS $Parent")) { throw "Picker check failed: $log" }
    if ($Parent -eq 'both') {
        # The picker smoke test explicitly presents the modal a second time after cancel.
        $expected=if ($ParentPicker) { 2 } else { 1 }
        if ($notices.Count -ne $expected -or !$notices[0].Contains("($Language)")) { throw "Expected $expected $Language parent conflict popup(s): $log" }
    } elseif ($notices.Count) { throw "Unexpected parent conflict popup: $log" }
    if ($Parent -in 'both','none') {
        if (!($lines -match 'Enable exactly one') -or ($lines -match '\[GZR_KZB\] (Selected |\[Content\])|Finished mod initialization.*\(GZR_KZB\.')) { throw "Unsafe parent selection: $log" }
        Write-Output "PASS: $Parent -> expansion inactive"
        if ($ReportCases) { Write-Output "GZR_TEST_PASS|$Parent|$case|$log" }
        return
    }
    $order=($lines -match 'Finished mod initialization.*\((GZR_KZB|(?:My)?GuZhenRen)\)')
    if ($order.Count -ne 2 -or ($order[0] -match '\(GZR_KZB\)') -ne $First.IsPresent) { throw "Wrong load order: $log" }
    if ($QuickSl) {
        $slOrder=$lines -match 'Finished mod initialization.*\((QuickSlAndRerollStart|GZR_KZB)\)'
        if ($slOrder.Count -ne 2 -or ($slOrder[0] -match '\(QuickSlAndRerollStart\)') -ne ($QuickSl -eq 'before')) { throw "Wrong QuickSL order: $log" }
        $lines -match '\[CombatCheck\] (QuickSL|Act4: A|FAIL)'
    }
    & $Python -X utf8 -B tools/verify_parent.py $log $Parent
    if ($LASTEXITCODE) { throw "Wrong content: $log" }
    if ($Filter -and !($lines -match '\[CombatCheck\] PASS')) { throw "Combat failed: $log" }
    # A background turn can die or report a sync failure even when the foreground check passed.
    if ($Filter -and ($lines -match '\[ERROR\].*(turn loop died|State divergence (detected|message received)|Replay state diverged)')) {
        throw "Combat synchronization failed: $log"
    }
    if ($Filter -eq 'duke' -and ($lines -match '\[ERROR\].*(Act 4 is not yet implemented|EpochModel was not found)')) {
        throw "Court victory attempted unavailable character unlock: $log"
    }
    if ($Filter -eq 'act4' -and ($lines -match '\[ERROR\].*LONG_GONG_ENCOUNTER.*doesn''t have any dominion set')) {
        throw "Dread tried to apply a missing Long Gong dominion: $log"
    }
    if ($Things) {
        if (!($lines -match 'Finished mod initialization.*\(STS2_Things\)') -or !(Select-String -LiteralPath $log -SimpleMatch '[ThingsCapture]')) { throw "Missing STS2_Things capture evidence: $log" }
        (Select-String -LiteralPath $log -SimpleMatch '[ThingsCapture]').Line
    }
    if ($Cards) {
        if (!(Select-String -LiteralPath $log -SimpleMatch "localization entries for language '$Language'")) { throw "Wrong language: $log" }
        foreach ($test in 'verify_paths','verify_year_beast','verify_lineages') {
            & $Python -X utf8 -B "tools/$test.py" --deployed $dest --log $log
            if ($LASTEXITCODE) { throw "$test failed: $log" }
        }
    }
    # Emit a receipt only after all checks for this exact case have passed.
    if ($ReportCases) { Write-Output "GZR_TEST_PASS|$Parent|$case|$log" }
}

Push-Location $root
try {
    $createdStage=New-Item -ItemType Directory -Path $stage
    $createdProfile=New-Item -ItemType Directory -Path $accountDir
    foreach ($item in 'SlayTheSpire2.exe','SlayTheSpire2.pck','data_sts2_windows_x86_64','release_info.json','fmod.dll','fmodstudio.dll','libGodotFmod.windows.template_release.x86_64.dll','libspine_godot.windows.template_release.x86_64.dll','crashpad_handler.exe','crashpad_wer.dll') {
        Copy-Item -LiteralPath "$Game\$item" -Destination $stage -Recurse
    }
    New-Item -ItemType Directory -Path "$stage\mods" | Out-Null
    Copy-Item -LiteralPath "$Workshop\3747602295" -Destination "$stage\mods\3747602295" -Recurse
    if ($QuickSl) { Copy-Item -LiteralPath $slPath -Destination "$stage\mods\QuickSlAndRerollStart" -Recurse }
    if ($Things) { Copy-Item -LiteralPath $thingsPath -Destination "$stage\mods\STS2_Things" -Recurse }
    if ($ParentPicker) {
        try {
            Build-Expansion -WithPicker
            foreach ($id in '3781723792','3841944180') { Copy-Item -LiteralPath "$Workshop\$id" -Destination "$stage\mods\$id" -Recurse }
            Test-Load both -First
            Test-Load GuZhenRen -First
            Test-Load MyGuZhenRen -First
        } finally { Build-Expansion }
        return
    }
    Build-Expansion
    # Confirm the absent parent really is absent, not only disabled in settings.
    foreach ($parent in 'MyGuZhenRen','GuZhenRen') {
        $id=if ($parent -eq 'MyGuZhenRen') { '3841944180' } else { '3781723792' }
        Copy-Item -LiteralPath "$Workshop\$id" -Destination "$stage\mods\$id" -Recurse
        if (!$CombatOnly) { Test-Load $parent -First -Only }
        if ($parent -eq 'MyGuZhenRen') {
            $copy=(Resolve-Path -LiteralPath "$stage\mods\3841944180").Path
            if ($copy -ne "$stage\mods\3841944180") { throw 'Unexpected test path' }
            Move-Item -LiteralPath $copy -Destination "$stage\3841944180"
        }
    }
    $copy=(Resolve-Path -LiteralPath "$stage\3841944180").Path
    if ($copy -ne "$stage\3841944180") { throw 'Unexpected test path' }
    Move-Item -LiteralPath $copy -Destination "$stage\mods\3841944180"
    if ($Combat -or $CombatOnly) {
        try {
            Build-Expansion -WithTests
            $filters=if ($CombatOnly) { $CombatOnly } else { 'arts','court','moves','realm','comfort','soul','canon','feast','renewal','exhaust','marks','all','balance' }
            if ($IncludeRoutes) { $filters += @('road','tempo','wolves','crown','seal','soului','act4','future','voice','time','duke','party','slaves','refine','refinecamp','refineevents','refinepool','refinemoves','refinepaths','refineroad','opening','openplay','openroad','rule','theft','wind','earth','bone','metal','luck','roots','taste','foodoffers','light','lightmoves','retinue','retinuebook','soulgrowth','human','humanroute','ascend','furnace','opportunity','market','pace','tribulation','parentcards','qi','qimoves','qiarts','qifruit','qigu','qilegacy','qiitems','qiduke','sanqi','wilda','wildb','journey','trails','trade') }
            foreach ($parent in 'MyGuZhenRen','GuZhenRen') {
                foreach ($filter in $filters) {
                    if ($filter -in 'wolves','retinue','retinuebook' -and $parent -ne 'GuZhenRen') { continue }
                    if ($filter -eq 'slaves' -and $parent -ne 'MyGuZhenRen') { continue }
                    Test-Load $parent -First -Filter $filter
                }
            }
        } finally { Build-Expansion }
    }
    if ($CombatOnly) { return }
    $names=& $Python -X utf8 -B tools/verify_paths.py --names --deployed $dest
    if ($LASTEXITCODE -or !$names) { throw 'Missing card assets' }
    $powers=& $Python -X utf8 -B tools/verify_lineages.py --powers --deployed $dest
    if ($LASTEXITCODE -or !$powers) { throw 'Missing lineage assets' }
    foreach ($parent in 'MyGuZhenRen','GuZhenRen') {
        Test-Load $parent -First -Cards
        Test-Load $parent -Cards -Language eng
    }
    Test-Load none -First
    Test-Load both -First
} finally {
    $env:GZR_KZB_CHECK_CARDS=$oldCards
    $env:GZR_KZB_CHECK_POWERS=$oldPowers
    $env:GZR_KZB_CHECK_COMBAT=$oldCombat
    $env:GZR_KZB_TEST_THINGS=$oldThings
    Pop-Location
    foreach ($dir in @($createdProfile,$createdStage)) {
        if ($dir -and $dir.FullName -in @($accountDir,$stage) -and (Resolve-Path -LiteralPath $dir.FullName).Path -eq $dir.FullName) {
            Remove-Item -LiteralPath $dir.FullName -Recurse -Force
        }
    }
}
