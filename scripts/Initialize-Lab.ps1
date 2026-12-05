$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    if (-not (Test-Path .env)) {
        throw 'Create .env from .env.example and set your local passwords first.'
    }

    docker compose up -d --wait --wait-timeout 180
    if ($LASTEXITCODE -ne 0) { throw 'Docker startup failed.' }

    docker compose exec -T kafka /opt/kafka/bin/kafka-topics.sh --create --if-not-exists --topic instruments --bootstrap-server kafka:19092 --partitions 1 --replication-factor 1
    if ($LASTEXITCODE -ne 0) { throw 'Kafka topic setup failed.' }

    Get-Content -Raw database/seed.sql | docker compose exec -T postgres psql -X -v ON_ERROR_STOP=1 -U labuser -d ddbt_lab2
    if ($LASTEXITCODE -ne 0) { throw 'SQL seeding failed.' }

    dotnet build DdbtLab2.slnx
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    Write-Host 'Ready. Start Producer and Consumer in separate terminals.'
}
finally { Pop-Location }
