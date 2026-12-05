# DDBT — Lab 2

Distributed Database Theory: data synchronization between SQL and MongoDB using Apache Kafka.

## Objective

Implement two independent services that synchronize new and updated records from a relational database to MongoDB using Kafka messages, without creating duplicate documents.

## Proposed architecture

```text
PostgreSQL -> Producer -> Kafka topic -> Consumer -> MongoDB
```

- Producer: periodically reads new or updated SQL records and publishes JSON messages with a stable record ID as the key.
- Consumer: reads messages, deserializes JSON and performs an upsert in MongoDB using the same stable ID.

## Proposed technology stack

C# / .NET, Entity Framework Core, PostgreSQL, Apache Kafka (KRaft), MongoDB, Docker Compose.

## Proposed domain

Financial instrument reference data (synthetic demonstration data only). The final schema will be defined during the database design stage.

## Implementation plan

- [ ] Verify local development environment
- [ ] Design the SQL schema and message contract
- [ ] Configure database and Kafka infrastructure
- [ ] Implement Producer and change detection
- [ ] Implement Consumer and idempotent upsert
- [ ] Add basic error handling
- [ ] Verify INSERT, UPDATE and duplicate delivery end to end
- [ ] Document launch and demonstration steps

## Status

Project initialization. The services and integration tests have not yet been implemented.
