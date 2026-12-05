# DDBT — Lab 2

Distributed synchronization service between SQL and MongoDB using Apache Kafka.

## Objective and architecture

Synchronize inserted and updated financial instrument reference records from
PostgreSQL (the source of truth) to MongoDB through two independent .NET services.

```text
PostgreSQL -> Producer -> Kafka (instruments) -> Consumer -> MongoDB
```

- Producer polls PostgreSQL every five seconds using EF Core, detects changes
  per ID, serializes complete records to JSON and publishes with an integer key.
- Kafka stores messages in one partition of the instruments topic.
- Consumer deserializes messages and upserts MongoDB documents by SQL ID as
  _id. Offsets are manually committed only after acknowledged MongoDB writes.
- Both services run on the host; Docker Compose runs PostgreSQL, Kafka and MongoDB.

## Stack

.NET 10, C#, EF Core / Npgsql, Confluent.Kafka, MongoDB.Driver, PostgreSQL 17,
Apache Kafka 4.3.1 (KRaft), MongoDB 8.0, Docker Compose.

## Quick start (Windows / PowerShell)

Prerequisites: .NET 10 SDK, Docker Desktop with Compose, Git.

For a new installation only, copy .env.example to .env and replace both
passwords with local values. Never commit .env. Existing installations should
keep their current .env and volumes.

From the repository root:

```powershell
.\scripts\Initialize-Lab.ps1
```

The script starts containers, creates the topic if absent, seeds missing
initial rows without overwriting existing records, and builds the solution.

Open two separate terminals at the repository root:

```powershell
# Terminal 1
dotnet run --no-build --project Producer
```

```powershell
# Terminal 2
dotnet run --no-build --project Consumer
```

In a third terminal:

```powershell
.\scripts\Verify-Sync.ps1
.\scripts\Demo-Changes.ps1
```

For duplicate delivery, stop only Producer with Ctrl+C and restart it. It
republishes current rows. Wait for Consumer to log replayed messages as
UNCHANGED, then run Verify-Sync.ps1 again. Document count must not increase.
Stop both services with Ctrl+C, then optionally run docker compose stop.
Do not use docker compose down -v unless you explicitly want to delete the lab data.

See [demonstration guide](docs/demo.md) for manual commands, expected outputs,
failure recovery and evidence to capture. See [data model](docs/data-model.md),
[polling algorithm](docs/producer-polling.md), and
[defense questions (Ukrainian)](docs/defense.md).

## Scope and limitations

One direction, INSERT and UPDATE only. Eventual consistency, not synchronous
cross-database transactions. Producer checkpoints are in memory; restart
republishes rows. Kafka producer idempotence and MongoDB upsert support safe
replay of current records, but this is not end-to-end exactly-once delivery.
Consumer stops on invalid messages or processing/commit failure to avoid
skipping uncommitted offsets; fix the problem and restart it.
The deployment uses one instance of each component with no broker redundancy.
Full-row polling is suitable for the small lab dataset; it does not capture
every intermediate change or deletions.

## Implementation status

Source code, infrastructure and verification scripts are implemented.
PostgreSQL, trigger, Producer SQL reads and initial Kafka publication were
verified on the original Windows environment. Final Consumer build and
end-to-end INSERT, UPDATE and replay tests must be run locally; no passing
results are claimed before those checks.
