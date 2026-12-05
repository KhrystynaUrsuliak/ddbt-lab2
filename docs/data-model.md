# Data model and message contract

PostgreSQL is the source of truth. MongoDB holds a synchronized projection.
The lab synchronizes inserts and updates only; deletions and bidirectional
synchronization are outside the current scope.

## PostgreSQL

Table: instruments

| Column | Type | Purpose |
| --- | --- | --- |
| id | INTEGER identity, primary key | Stable record identifier |
| isin | VARCHAR(12), unique | Instrument identifier in the sample domain |
| name | VARCHAR(255) | Instrument name |
| instrument_type | VARCHAR(50) | Instrument category |
| currency | VARCHAR(3) | Three-letter currency code |
| updated_at | TIMESTAMPTZ | Last modification time |

The database assigns updated_at on insert and refreshes it through a trigger
on update. A composite index supports ordered polling by timestamp and ID.
Producer uses a per-ID in-memory checkpoint instead of a global timestamp
watermark. See [producer-polling.md](producer-polling.md).

## Kafka

Topic: instruments
Key: SQL id (integer, four-byte big-endian Kafka integer serializer)
Value: UTF-8 JSON, for example (illustrative values):

```json
{
  "id": 1,
  "isin": "US0378331005",
  "name": "Apple Inc.",
  "instrumentType": "EQUITY",
  "currency": "USD",
  "updatedAt": "2026-12-05T07:00:00Z"
}
```

The message contains the complete record, not only the changed fields.
The timestamp is serialized in UTC.

## MongoDB

Database: ddbt_lab2
Collection: instruments

```javascript
{
  _id: 1,
  isin: "US0378331005",
  name: "Apple Inc.",
  instrumentType: "EQUITY",
  currency: "USD",
  updatedAt: ISODate("2026-12-05T07:00:00Z")
}
```

The SQL primary key becomes MongoDB's _id. Consumer performs ReplaceOne
with IsUpsert enabled and commits the Kafka offset only after an acknowledged
MongoDB write. Replaying the same message cannot create another document with
the same _id. MongoDB BSON dates have millisecond precision; PostgreSQL has
microsecond precision. Verification compares timestamps at millisecond precision.

## Scope and assumptions

One record per ISIN is a simplified academic model. The ISIN constraint
checks the basic format, not the full check-digit algorithm. Demonstration
data are illustrative, not production market data.
