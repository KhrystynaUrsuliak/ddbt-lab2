param(
    [ValidateRange(5, 600)]
    [int]$TimeoutSeconds = 60
)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $dll = 'Consumer/bin/Debug/net10.0/Consumer.dll'
    if (-not (Test-Path $dll)) { throw 'Run dotnet build DdbtLab2.slnx first.' }

    $sql = @'
SELECT COALESCE(json_agg(row_to_json(t) ORDER BY t.id), '[]'::json)
FROM (
    SELECT id, isin, name, instrument_type AS "instrumentType", currency,
           floor(extract(epoch FROM updated_at) * 1000)::bigint AS "updatedAtUnixMs"
    FROM instruments
) t;
'@

    $fields = @('isin', 'name', 'instrumentType', 'currency', 'updatedAtUnixMs')
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $sqlRaw = $sql | docker compose exec -T postgres psql -X -qAt -v ON_ERROR_STOP=1 -U labuser -d ddbt_lab2
        if ($LASTEXITCODE -ne 0) { throw 'SQL snapshot failed.' }
        $mongoRaw = dotnet $dll --snapshot
        if ($LASTEXITCODE -ne 0) { throw 'MongoDB snapshot failed.' }

        $sqlParsed = ConvertFrom-Json -InputObject ($sqlRaw -join [Environment]::NewLine)
        $mongoParsed = ConvertFrom-Json -InputObject ($mongoRaw -join [Environment]::NewLine)
        $source = @($sqlParsed | Where-Object { $null -ne $_ })
        $target = @($mongoParsed | Where-Object { $null -ne $_ })

        $byId = @{}
        foreach ($row in $target) { $byId[[string]$row.id] = $row }
        $issues = @()
        if ($source.Count -ne $target.Count) {
            $issues += "Count mismatch: SQL=$($source.Count); MongoDB=$($target.Count)"
        }
        if ($byId.Count -ne $target.Count) { $issues += 'Duplicate target IDs.' }

        foreach ($row in $source) {
            $key = [string]$row.id
            if (-not $byId.ContainsKey($key)) {
                $issues += "Missing MongoDB id=$key"
                continue
            }
            foreach ($field in $fields) {
                if ($row.$field -cne $byId[$key].$field) {
                    $issues += "Mismatch: id=$key, field=$field"
                }
            }
        }

        if ($issues.Count -eq 0) {
            Write-Host "PASS: SQL=$($source.Count); MongoDB=$($target.Count). All IDs and fields match."
            $target | Sort-Object id | Format-Table id, isin, name, instrumentType, currency -AutoSize | Out-Host
            return
        }

        if ($timer.Elapsed.TotalSeconds -ge $TimeoutSeconds) { break }
        Start-Sleep -Seconds 2
    } while ($true)

    throw ("FAIL: synchronization did not converge. " + ($issues -join '; '))
}
finally { Pop-Location }
