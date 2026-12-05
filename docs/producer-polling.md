# Producer polling

The Producer reads a fresh, untracked snapshot of the instruments table every
five seconds (plus the time spent processing the preceding poll). It remembers
the last processed updated_at for each stable SQL ID in an in-memory dictionary.

- Unknown ID: new record.
- Known ID with a different updated_at: updated record.
- Known ID with the same updated_at: unchanged record.

At this stage processing means writing a console log. When Kafka publishing is
added, the dictionary must be updated only after a successful delivery report.

This approach intentionally scans all rows to avoid relying on a global
timestamp watermark, which could miss a late-committing transaction. The
dictionary is lost on restart, so the first poll reprocesses all current rows.
The future Consumer's upsert makes replay safe for the final state.

Limitations: designed for a small lab table; O(n) read and memory costs.
It synchronizes current row state rather than every intermediate update.
Changes with an identical timestamp are not detected, and deletes are out of
scope. A production design may use CDC or a transactional outbox instead.
