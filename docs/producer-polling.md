# Producer polling and publishing

The Producer reads a fresh, untracked snapshot of the instruments table every
five seconds (plus the time spent processing the preceding poll). It remembers
the last successfully published updated_at for each stable SQL ID in an
in-memory dictionary.

- Unknown ID: new record.
- Known ID with a different updated_at: updated record.
- Known ID with the same updated_at: unchanged record.

Each changed record is serialized as camelCase JSON and published to the
instruments topic with the integer SQL ID as the message key. The dictionary is
updated only after Kafka reports successful persistence. On failure the next
poll retries the latest row state. Unchanged polls do not generate log output.

Kafka producer idempotence protects against duplicates from internal producer
retries within a session. It does not eliminate all possible duplicates across
application restarts or uncertain delivery outcomes. Consumer upsert will be
required to make repeated record delivery safe.

This approach intentionally scans all rows to avoid relying on a global
timestamp watermark, which could miss a late-committing transaction. The
dictionary is lost on restart, so the first poll republishes all current rows.

Limitations: designed for a small lab table; O(n) read and memory costs.
It synchronizes current row state rather than every intermediate update.
Changes with an identical timestamp are not detected, and deletes are out of
scope. The single Kafka broker has no redundant replicas.
A production design may use CDC or a transactional outbox instead.

## Local configuration

POSTGRES_PASSWORD is read from the process environment if present; otherwise
the service reads the local, git-ignored .env file at the solution root.
The simple reader supports the lab's plain KEY=value settings and optional
matching outer quotes; it is not a general Docker Compose dotenv parser.
