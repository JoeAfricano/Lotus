# Memory leak check for the Lotus window (Debug build, dev instance; nothing in Windows is changed).
# Starts Lotus.App.exe --dev-instance, walks the left menu by UI Automation (Home, My Games, Optimize, Game list, Tools,
# Diary) for N loops, and asks Lotus for its own light-mode trim (minimize: pages dropped, full GC, working set returned)
# before and after. Fails (exit code 1) when private memory grows more than -MaxMbPerLoop per loop, or when more than
# -MaxLivePages pages are still alive after the trim (the "Leak check: live pages N" log line exists only in Debug builds).
# It never clicks Play, Continue, Install or Exit. Build first: dotnet build Lotus.slnx -c Debug -p:Platform=x64
# Usage: powershell -ExecutionPolicy Bypass -File tools\Test-LotusLeak.ps1 [-Loops 10] [-MaxMbPerLoop 8] [-MaxLivePages 2]
param([int]$Loops = 10, [string[]]$Pages = @('nav-games', 'nav-optimize', 'nav-gamelist', 'nav-tools', 'nav-diary', 'nav-home'), [double]$MaxMbPerLoop = 8, [int]$MaxLivePages = 2,
      [string]$Exe = (Join-Path $PSScriptRoot '..\src\Lotus.App\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\Lotus.App.exe'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]
$logs = Join-Path $env:LOCALAPPDATA 'Lotus\Logs'

$proc = Start-Process (Resolve-Path $Exe) -ArgumentList '--dev-instance' -PassThru
try {
    $window = $null
    for ($i = 0; $i -lt 60 -and -not $window; $i++) {
        Start-Sleep 1
        $window = $AE::RootElement.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $proc.Id)))
    }
    if (-not $window) { throw 'The Lotus window did not appear.' }
    Start-Sleep 12 # first page, library scan

    function Select-Page([string]$id) {
        $item = $window.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)))
        if (-not $item) { throw "Menu item $id not found." }
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $watch.Stop(); Start-Sleep -Milliseconds 1500
        $watch.ElapsedMilliseconds
    }
    # Minimize: Lotus drops its pages after 3 s, runs a compacting GC and trims; read its own log lines.
    function Invoke-Trim {
        $log = Get-ChildItem $logs -Filter 'lotus-*.jsonl' | Sort-Object LastWriteTime | Select-Object -Last 1
        $before = @(Get-Content $log.FullName).Count
        $state = $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
        $state.SetWindowVisualState('Minimized')
        $memory = $null; $live = $null
        for ($i = 0; $i -lt 30 -and $null -eq $live; $i++) {
            Start-Sleep 1
            foreach ($line in @(Get-Content $log.FullName | Select-Object -Skip $before)) {
                $o = $line | ConvertFrom-Json
                if ($null -ne $o.Properties.PrivateAfter) { $memory = [int]$o.Properties.PrivateAfter }
                if ($null -ne $o.Properties.LivePages) { $live = [int]$o.Properties.LivePages }
            }
        }
        $state.SetWindowVisualState('Normal'); Start-Sleep 8
        if ($null -eq $memory) { throw 'No light-mode trim in the log (is this a Debug build, with light mode on?).' }
        [pscustomobject]@{ PrivateMb = $memory; LivePages = $live }
    }

    foreach ($p in $pages) { [void](Select-Page $p) } # warm-up: first visit builds each page
    $start = Invoke-Trim
    $times = @{}; foreach ($p in $pages) { $times[$p] = New-Object System.Collections.Generic.List[long] }
    # A trim halfway tells a one-time cost (paid in the first half) from a leak (the second half grows as much).
    $half = [int][Math]::Floor($Loops / 2); $middle = $null
    for ($loop = 1; $loop -le $Loops; $loop++)
    {
        foreach ($p in $pages) { $times[$p].Add((Select-Page $p)) }
        if ($loop -eq $half -and $half -gt 0 -and $half -lt $Loops) { $middle = Invoke-Trim }
    }
    $end = Invoke-Trim

    foreach ($p in $pages) {
        $sorted = $times[$p] | Sort-Object
        '{0,-13} median={1,4} ms  max={2,4} ms' -f $p, $sorted[[int][Math]::Floor($sorted.Count / 2)], $sorted[-1]
    }
    $perLoop = ($end.PrivateMb - $start.PrivateMb) / $Loops
    'Private memory after trim: {0} -> {1} MB ({2:N1} MB per loop, limit {3})' -f $start.PrivateMb, $end.PrivateMb, $perLoop, $MaxMbPerLoop
    if ($middle) { 'First half: {0:N1} MB per loop. Second half: {1:N1} MB per loop' -f (($middle.PrivateMb - $start.PrivateMb) / $half), (($end.PrivateMb - $middle.PrivateMb) / ($Loops - $half)) }
    'Live pages after trim: {0} (limit {1})' -f $(if ($null -eq $end.LivePages) { 'n/a (Release build)' } else { $end.LivePages }), $MaxLivePages
    $failed = $perLoop -gt $MaxMbPerLoop -or ($null -ne $end.LivePages -and $end.LivePages -gt $MaxLivePages)
    if ($failed) { 'FAILED: Lotus is keeping memory across page visits.'; exit 1 }
    'OK'
}
finally { if (-not $proc.HasExited) { Stop-Process -Id $proc.Id } }
