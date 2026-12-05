# Demonstration and integration tests

## 1. Setup

Run from the repository root in PowerShell. Keep the existing .env and Docker
volumes. For a new clone, create .env from .env.example with local passwords.

```powershell
.\scripts\Initialize-Lab.ps1
docker compose ps
docker compose exec kafka /opt/kafka/bin/kafka-topics.sh --describe --topic instruments --bootstrap-server kafka:19092
```

Expected: three healthy containers and the instruments topic with one partition.
If PowerShell blocks local scripts, review them and use a process-scoped
RemoteSigned policy, or run the commands in the scripts manually.

## 2. Run the two independent services

Terminal 1: dotnet run --no-build --project Producer

Terminal 2: dotnet run --no-build --project Consumer

Producer logs published key, partition, offset and JSON. Consumer logs
INSERT, UPDATE or UNCHANGED followed by the committed offset.

Terminal 3: .\scripts\Verify-Sync.ps1

Expected: PASS, same row/document counts and matching fields by ID. The
verification script compares SQL and MongoDB snapshots including timestamp
at BSON millisecond precision, and waits for eventual consistency.

## 3. Observe Kafka

Optional fourth terminal:

```powershell
docker compose exec kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:19092 --topic instruments --from-beginning --property print.key=true --property key.deserializer=org.apache.kafka.common.serialization.IntegerDeserializer
```

This uses a separate console consumer, not the application's consumer group.
Stop it with Ctrl+C. Producer and Consumer can remain running.

## 4. INSERT and UPDATE

With both services running, execute in terminal 3:

```powershell
.\scripts\Demo-Changes.ps1
```

The script inserts a new synthetic instrument, waits for SQL and MongoDB
to match, changes the same row, and verifies the matching updated document.
It intentionally leaves the test row in the database as demonstration data.

Manual alternative:

```powershell
docker compose exec postgres psql -U labuser -d ddbt_lab2
```

```sql
INSERT INTO instruments (isin, name, instrument_type, currency)
VALUES ('ZZ0000000001', 'Demo Instrument', 'EQUITY', 'EUR')
RETURNING id, updated_at;
```

Use an unused synthetic ISIN if this value exists. Observe NEW in Producer
and INSERT in Consumer, then update the same instrument:

```sql
UPDATE instruments SET name = 'Demo Instrument Updated'
WHERE isin = 'ZZ0000000001';
SELECT * FROM instruments ORDER BY id;
```

Exit psql with \q. Verify again with the PowerShell script.

## 5. Duplicate delivery

Record the count from Verify-Sync.ps1. Stop only Producer (Ctrl+C) and
start it again, leaving Consumer running. Since Producer's dictionary is
empty after restart, it publishes every current row again with new offsets.
Observe the Consumer's UNCHANGED logs for replayed current documents.
Then rerun Verify-Sync.ps1. The number of documents must remain equal
to the SQL count and the data must match.

This tests application-level duplicate delivery, rather than only internal
Kafka producer retry deduplication.

## 6. Inspect MongoDB directly

```powershell
docker compose exec mongodb mongosh --username labadmin --authenticationDatabase admin
```

Enter the existing MONGO_PASSWORD when prompted (never share it).
In mongosh:

```javascript
use ddbt_lab2
db.instruments.find().sort({_id: 1})
db.instruments.countDocuments()
```

Exit with exit.

## 7. Recovery and shutdown

If MongoDB is unavailable, Consumer does not commit the failed record and
stops with a nonzero exit code. Restore MongoDB and restart Consumer using
the same group ID; it resumes from committed offsets. If Kafka fails,
Producer retries on subsequent polls. Invalid messages require investigation
rather than silently skipping offsets. Run only one Producer and one
application Consumer for this lab.

Ctrl+C stops each application. docker compose stop stops infrastructure
without deleting volumes. No reset is required for normal use.

## Evidence checklist (capture real outputs)

- Docker containers healthy and Kafka topic description.
- SQL table, inserted row and updated timestamp.
- Producer logs with key, offset and JSON for INSERT and UPDATE.
- Kafka topic content and Consumer logs.
- MongoDB documents before and after update.
- PASS after initial sync, INSERT, UPDATE and duplicate replay.
- Document count before and after replay.

Expected outputs are not measured results. Capture actual outputs during
the final local run.
