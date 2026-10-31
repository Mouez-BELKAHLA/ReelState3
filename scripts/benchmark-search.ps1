param(
    [string]$Base = 'http://localhost:8080',
    [int]$Runs = 15,
    [string]$Label = 'run'
)

$cases = [ordered]@{
    'newest (no filter)'        = 'sortBy=newest'
    'text q=villa'              = 'q=villa'
    'filters type+city+rooms'   = 'propertyType=apartment&city=tunis&minRooms=2&maxRooms=4'
    'features=garden'           = 'features=garden'
    'preferences=quiet'         = 'preferences=quiet'
    'sortBy=popular'            = 'sortBy=popular'
}

function Get-Median([double[]]$v) {
    $s = $v | Sort-Object
    $n = $s.Count
    if ($n -eq 0) { return $null }
    if ($n % 2 -eq 1) { return $s[[int](($n - 1) / 2)] }
    return ($s[$n / 2 - 1] + $s[$n / 2]) / 2
}

function Call-Search([string]$qs, [int]$page) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    try {
        $r = Invoke-WebRequest "$Base/api/Property/search?$qs&page=$page&limit=20" -UseBasicParsing -TimeoutSec 120
        $sw.Stop()
        return [pscustomobject]@{ Ok = $true; Ms = $sw.Elapsed.TotalMilliseconds; Cache = ($r.Headers['X-Cache'] | Select-Object -First 1); Status = $r.StatusCode }
    } catch {
        $sw.Stop()
        $code = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
        return [pscustomobject]@{ Ok = $false; Ms = $sw.Elapsed.TotalMilliseconds; Cache = ''; Status = $code }
    }
}

"Benchmark '$Label' against $Base  ($Runs timed runs per case, cache bypassed by varying the page)"
$rows = @()
foreach ($name in $cases.Keys) {
    $qs = $cases[$name]
    $null = Call-Search $qs 100          # warm-up (JIT, connection pool), not counted
    $times = @(); $hits = 0; $errors = 0
    for ($i = 0; $i -lt $Runs; $i++) {
        $res = Call-Search $qs (2 + $i)  # pages 2..(Runs+1): every call is a different cache key
        if (-not $res.Ok) { $errors++; continue }
        if ($res.Cache -ne 'MISS') { $hits++; continue }
        $times += $res.Ms
    }
    $rows += [pscustomobject]@{
        Case     = $name
        Median   = if ($times.Count) { [math]::Round((Get-Median $times), 1) } else { $null }
        Min      = if ($times.Count) { [math]::Round(($times | Measure-Object -Minimum).Minimum, 1) } else { $null }
        Max      = if ($times.Count) { [math]::Round(($times | Measure-Object -Maximum).Maximum, 1) } else { $null }
        Counted  = $times.Count
        Errors   = $errors
        NotMiss  = $hits
    }
}
$rows | Format-Table -AutoSize
$out = Join-Path $PSScriptRoot "benchmark-$Label.csv"
$rows | Export-Csv -NoTypeInformation -Path $out
"Saved: $out"