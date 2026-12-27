<#
    Runs the in-game combat test suite against the deployed mod on RimWorld 1.7, in a throwaway save-data folder.
    Exit codes: 0 all checks passed, 1 a check failed or an exception was logged, 2 no report.
    -ExtraMods takes package IDs; -ExtraModPaths takes mod folders that aren't installed. The game only loads
    command-line mods from its local Mods folder, so any that aren't there are copied in for the run and removed after.
#>
[CmdletBinding()]
param(
    [int]    $Seed = 0,
    [int]    $TimeoutMinutes = 12,
    [string] $RimWorldPath = $(if ($env:RimWorldRoot) { $env:RimWorldRoot } elseif ($env:RIMWORLD_DIR) { $env:RIMWORLD_DIR } else { 'C:\Program Files (x86)\Steam\steamapps\common\RimWorld' }),
    [switch] $KeepSandbox,
    [string[]] $ExtraMods = @(),
    [string[]] $ExtraModPaths = @()
)

$ErrorActionPreference = 'Stop'

$exe = Join-Path $RimWorldPath 'RimWorld.exe'
if (-not (Test-Path $exe)) { Write-Error "RimWorld 1.7 not found at $exe"; exit 2 }

$repo = Split-Path $PSScriptRoot -Parent
$dllName = 'VanillaCombatOverhaul.dll'
$builds = @('1.6', '1.7') | ForEach-Object { Join-Path $repo "$_\Assemblies\$dllName" } | Where-Object { Test-Path $_ }
if (-not $builds) { Write-Error "Mod assembly not built under $repo\1.6 or 1.7"; exit 2 }

$packageId = ([xml](Get-Content (Join-Path $repo 'About\About.xml') -Raw)).ModMetaData.packageId
$deployed = Get-ChildItem (Join-Path $RimWorldPath 'Mods') -Directory | Where-Object {
    $about = Join-Path $_.FullName 'About\About.xml'
    (Test-Path $about) -and ([xml](Get-Content $about -Raw)).ModMetaData.packageId -eq $packageId
} | Select-Object -First 1
if (-not $deployed) { Write-Error "No deployed copy of $packageId. Deploy with Deploy-Mod.ps1 first."; exit 2 }
foreach ($dll in $builds) {
    $deployedDll = Join-Path $deployed.FullName $dll.Substring($repo.Length + 1)
    if (-not (Test-Path $deployedDll) -or (Get-FileHash $dll).Hash -ne (Get-FileHash $deployedDll).Hash) {
        Write-Error "The deployed $($dll.Substring($repo.Length + 1)) differs from the repo build. Deploy with Deploy-Mod.ps1 first."
        exit 2
    }
}

$testMod = Join-Path $repo 'Tests\Mod'
$testPackageId = ([xml](Get-Content (Join-Path $testMod 'About\About.xml') -Raw)).ModMetaData.packageId
if (-not (Test-Path (Join-Path $testMod '1.7\Assemblies\VanillaCombatOverhaul.Tests.dll'))) {
    Write-Error "Test suite not built under $testMod. Deploy with Deploy-Mod.ps1 first, which builds it."
    exit 2
}
$testTarget = Join-Path $RimWorldPath 'Mods\Vanilla Combat Overhaul Tests'
if (Test-Path $testTarget) {
    $existing = Join-Path $testTarget 'About\About.xml'
    if (-not (Test-Path $existing) -or ([xml](Get-Content $existing -Raw)).ModMetaData.packageId -ne $testPackageId) {
        Write-Error "$testTarget exists and is not the test suite; not touching it."
        exit 2
    }
}

$sandbox = Join-Path $env:TEMP "vco-test-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
$configDir = Join-Path $sandbox 'Config'
New-Item -ItemType Directory -Path $configDir -Force | Out-Null

# Prefs from the real install avoid first-launch prompts.
$realConfig = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config'
foreach ($f in @('Prefs.xml', 'KeyPrefs.xml')) {
    $src = Join-Path $realConfig $f
    if (Test-Path $src) { Copy-Item $src (Join-Path $configDir $f) -Force }
}
# Runs muted.
$prefsPath = Join-Path $configDir 'Prefs.xml'
if (Test-Path $prefsPath) {
    $prefs = [System.IO.File]::ReadAllText($prefsPath) -replace '<volumeMaster>[^<]*</volumeMaster>', '<volumeMaster>0</volumeMaster>'
    [System.IO.File]::WriteAllText($prefsPath, $prefs)
}

function Get-PackageId([string] $folder) {
    $about = Join-Path $folder 'About\About.xml'
    if (-not (Test-Path $about)) { return $null }
    return ([xml](Get-Content $about -Raw)).ModMetaData.packageId
}

function Find-Mod([string] $root, [string] $id) {
    if (-not (Test-Path $root)) { return $null }
    return Get-ChildItem $root -Directory | Where-Object { (Get-PackageId $_.FullName) -eq $id } | Select-Object -First 1
}

$modsDir = Join-Path $RimWorldPath 'Mods'
$workshopDir = Join-Path (Split-Path (Split-Path $RimWorldPath -Parent) -Parent) 'workshop\content\294100'
$tempCopies = [ordered]@{}
$wanted = @('brrainz.harmony') + $ExtraMods
foreach ($path in $ExtraModPaths) {
    $id = Get-PackageId $path
    if (-not $id) { Write-Error "No About\About.xml with a packageId in $path"; exit 2 }
    $wanted += $id
    if (-not (Find-Mod $modsDir $id)) { $tempCopies[(Join-Path $modsDir "$(Split-Path $path -Leaf) (VCO test copy)")] = $path }
}
foreach ($id in $ExtraMods + @('brrainz.harmony')) {
    if ((Find-Mod $modsDir $id) -or ($tempCopies.Values | Where-Object { (Get-PackageId $_) -eq $id })) { continue }
    $workshop = Find-Mod $workshopDir $id
    if (-not $workshop) { Write-Error "$id is in neither $modsDir nor $workshopDir; pass its folder with -ExtraModPaths."; exit 2 }
    $tempCopies[(Join-Path $modsDir "$($workshop.Name) (VCO test copy)")] = $workshop.FullName
}
foreach ($target in $tempCopies.Keys) {
    if (Test-Path $target) { Write-Error "$target already exists; remove it or let the run that made it finish."; exit 2 }
}

# -mod takes a comma-separated list; Core and the DLCs are added automatically.
$mods = @($wanted | Select-Object -Unique) + @($packageId, $testPackageId)
$modArg = '-mod=' + (($mods | ForEach-Object { $_.ToLowerInvariant() }) -join ',')

# The trigger file is what the mod watches for; its contents are the RNG seed.
[System.IO.File]::WriteAllText((Join-Path $configDir 'vco_autotest.trigger'), "$Seed")
$resultPath = Join-Path $configDir 'vco_autotest_results.txt'
$logPath = Join-Path $sandbox 'game.log'
$errPath = Join-Path $sandbox 'game-stderr.log'

Write-Host "Sandbox : $sandbox"
Write-Host "Seed    : $(if ($Seed -eq 0) { 'unseeded' } else { $Seed })"
Write-Host "Mods    : $($mods -join ', ')"
Write-Host 'Launching RimWorld...'

$exitCode = 2
try {
    # Mirrored, so a copy left by an interrupted run is brought up to date; robocopy codes below 8 are success.
    robocopy $testMod $testTarget /MIR /NJH /NJS /NP /NFL /NDL | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying the test suite to $testTarget failed (robocopy $LASTEXITCODE)." }
    foreach ($target in $tempCopies.Keys) {
        Write-Host "Copying $($tempCopies[$target]) in for this run"
        robocopy $tempCopies[$target] $target /E /NJH /NJS /NP /NFL /NDL | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Copying $($tempCopies[$target]) to $target failed (robocopy $LASTEXITCODE)." }
    }

    # Not minimized: the game stops advancing frames in a minimized window and never reaches the map.
    $proc = Start-Process -FilePath $exe -ArgumentList "-savedatafolder=`"$sandbox`"", $modArg, '-NoFileLog' `
        -WindowStyle Normal -RedirectStandardOutput $logPath -RedirectStandardError $errPath -PassThru
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    $modsChecked = $false
    while (-not $proc.WaitForExit(2000)) {
        if (-not $modsChecked -and (Test-Path $logPath)) {
            $line = Select-String -Path $logPath -Pattern 'Running with command line mod list: (.*)$' | Select-Object -First 1
            if ($line) {
                $modsChecked = $true
                $loaded = $line.Matches[0].Groups[1].Value -split ',\s*'
                $missing = $mods | Where-Object { $loaded -notcontains $_.ToLowerInvariant() }
                if ($missing) {
                    Write-Warning "The game didn't load $($missing -join ', '); terminating."
                    try { $proc.Kill() } catch { }
                    Start-Sleep -Seconds 2
                    break
                }
            }
        }
        if ((Get-Date) -gt $deadline) {
            Write-Warning "Timed out after $TimeoutMinutes minutes; terminating."
            try { $proc.Kill() } catch { }
            Start-Sleep -Seconds 2
            break
        }
    }

    if (Test-Path $resultPath) {
        $report = Get-Content $resultPath -Raw
        $report -split "`r?`n" | Where-Object { $_ -cmatch '^\s*FAIL\s|^=== |^RESULT' } | ForEach-Object { Write-Host $_ }
        if ($report -match 'RESULT:\s*PASS') { $exitCode = 0 }
        elseif ($report -match 'RESULT:\s*FAIL') { $exitCode = 1 }
        else { Write-Warning 'Report present but no RESULT line found.' }
    }
    else {
        Write-Warning "No results file - the run crashed or never reached the map."
    }

    $logs = @($logPath, $errPath) | Where-Object { (Test-Path $_) -and (Get-Item $_).Length -gt 0 }
    if (-not $logs) {
        Write-Warning "The game wrote no console log to $logPath, so exceptions could not be checked."
        $exitCode = 2
    }
    else {
        Write-Host "Game log: $(($logs | ForEach-Object { (Get-Content $_).Count } | Measure-Object -Sum).Sum) lines checked."
        # Exceptions anywhere, and every warning or error except known engine and other-mod noise.
        $noise = '\[Vulkan\]|\[GraphicsDevice\]|\[NativeAllocationRuntime\]|Persistent allocation .* was not freed before shutdown' +
            '|windows_read_data_files_in_registry|needs to have <downloadUrl> and/or <steamWorkshopUrl> specified'
        $problems = Select-String -Path $logs -Pattern 'Exception', '^\S+\s+(WARN|ERROR)\s' |
            Where-Object { $_.Line -notmatch 'Duplicate stacktrace' -and $_.Line -notmatch $noise } |
            ForEach-Object { $_.Line.Trim() } | Group-Object | Sort-Object Count -Descending
        if ($problems) {
            Write-Host ''
            Write-Host 'Problems logged during the run:'
            $problems | ForEach-Object { Write-Host ("  {0,4} x {1}" -f $_.Count, $_.Name) }
            if ($exitCode -eq 0) { $exitCode = 1 }
        }
        if ($exitCode -eq 2) { Write-Host '--- tail of the game log ---'; Get-Content $logPath -Tail 40 }
    }
}
finally {
    if (Test-Path $testTarget) { Remove-Item -LiteralPath $testTarget -Recurse -Force -ErrorAction SilentlyContinue }
    foreach ($target in $tempCopies.Keys) {
        if (Test-Path $target) { Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($KeepSandbox -or $exitCode -ne 0) {
        Write-Host "Sandbox kept at $sandbox"
    }
    else {
        Remove-Item $sandbox -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host ''
Write-Host ("Exit code {0} ({1})" -f $exitCode, @{ 0 = 'all checks passed'; 1 = 'a check failed or an exception was logged'; 2 = 'no report' }[$exitCode])
exit $exitCode
