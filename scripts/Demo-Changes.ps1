$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    # A synthetic ISIN-shaped identifier, not a real listed instrument.
    $isin = 'ZZ' + (Get-Random -Minimum 1000000000 -Maximum 2147483647)
    $insert = "INSERT INTO instruments (isin, name, instrument_type, currency) VALUES ('$isin', 'Demo Instrument', 'EQUITY', 'EUR') RETURNING id;"
    $idRaw = $insert | docker compose exec -T postgres psql -X -qAt -v ON_ERROR_STOP=1 -U labuser -d ddbt_lab2
    if ($LASTEXITCODE -ne 0) { throw 'INSERT failed.' }
    $id = [int]($idRaw | Select-Object -First 1)

    Write-Host "INSERT test: SQL id=$id; ISIN=$isin"
    & (Join-Path $PSScriptRoot 'Verify-Sync.ps1')

    $update = "UPDATE instruments SET name = 'Demo Instrument Updated' WHERE id = $id;"
    $update | docker compose exec -T postgres psql -X -v ON_ERROR_STOP=1 -U labuser -d ddbt_lab2
    if ($LASTEXITCODE -ne 0) { throw 'UPDATE failed.' }

    Write-Host "UPDATE test: SQL id=$id"
    & (Join-Path $PSScriptRoot 'Verify-Sync.ps1')

    Write-Host 'INSERT and UPDATE tests passed. Restart Producer, observe replay in Consumer, then run Verify-Sync.ps1 again.'
}
finally { Pop-Location }
