using System.Text.Json;
using Confluent.Kafka;
using Consumer.Models;
using DdbtLab2.Configuration;
using MongoDB.Driver;

var password = LocalSettings.Get("MONGO_PASSWORD");
if (string.IsNullOrEmpty(password))
{
    Console.Error.WriteLine("Set MONGO_PASSWORD in .env or the local environment.");
    return 1;
}

if (args.Length > 1 || (args.Length == 1 && args[0] != "--snapshot"))
{
    Console.Error.WriteLine("Usage: Consumer [--snapshot]");
    return 1;
}

var mongoSettings = new MongoClientSettings
{
    Server = new MongoServerAddress("127.0.0.1", 27017),
    Credential = MongoCredential.CreateCredential("admin", "labadmin", password),
    ServerSelectionTimeout = TimeSpan.FromSeconds(10),
    ConnectTimeout = TimeSpan.FromSeconds(10)
};

var mongoClient = new MongoClient(mongoSettings);
var collection = mongoClient.GetDatabase("ddbt_lab2")
    .GetCollection<InstrumentDocument>("instruments")
    .WithWriteConcern(WriteConcern.WMajority);

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    shutdown.Cancel();
};

// Read-only diagnostic mode for the integration verification script.
if (args.Length == 1)
{
    try
    {
        var documents = await collection.Find(Builders<InstrumentDocument>.Filter.Empty)
            .SortBy(x => x.Id).ToListAsync(shutdown.Token);
        var snapshot = documents.Select(x => new
        {
            x.Id,
            x.Isin,
            x.Name,
            x.InstrumentType,
            x.Currency,
            UpdatedAtUnixMs = new DateTimeOffset(x.UpdatedAt).ToUnixTimeMilliseconds()
        });
        Console.WriteLine(JsonSerializer.Serialize(snapshot, jsonOptions));
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"MongoDB snapshot failed: {ex.Message}");
        return 1;
    }
}

const string topic = "instruments";
const string groupId = "ddbt-lab2-mongodb-sync";

var kafkaConfig = new ConsumerConfig
{
    BootstrapServers = "127.0.0.1:9092",
    BrokerAddressFamily = BrokerAddressFamily.V4,
    GroupId = groupId,
    AutoOffsetReset = AutoOffsetReset.Earliest,
    EnableAutoCommit = false,
    EnableAutoOffsetStore = false
};

using var consumer = new ConsumerBuilder<int, string>(kafkaConfig).Build();
Console.WriteLine($"Consumer started. Topic: {topic}; group: {groupId}. Press Ctrl+C to stop.");

try
{
    // Verify MongoDB connectivity before consuming records.
    await mongoClient.GetDatabase("ddbt_lab2")
        .RunCommandAsync<MongoDB.Bson.BsonDocument>(
            new MongoDB.Bson.BsonDocument("ping", 1),
            cancellationToken: shutdown.Token);

    Console.WriteLine("MongoDB connection successful.");
    consumer.Subscribe(topic);

    while (!shutdown.IsCancellationRequested)
    {
        var message = consumer.Consume(shutdown.Token);
        var document = JsonSerializer.Deserialize<InstrumentDocument>(
            message.Message.Value, jsonOptions)
            ?? throw new InvalidDataException("Empty instrument payload.");

        if (document.Id <= 0 || document.Id != message.Message.Key ||
            string.IsNullOrWhiteSpace(document.Isin) ||
            string.IsNullOrWhiteSpace(document.Name) ||
            string.IsNullOrWhiteSpace(document.InstrumentType) ||
            string.IsNullOrWhiteSpace(document.Currency) ||
            document.UpdatedAt == default || document.UpdatedAt.Kind != DateTimeKind.Utc)
            throw new InvalidDataException($"Invalid instrument at {message.TopicPartitionOffset}.");

        var filter = Builders<InstrumentDocument>.Filter.Eq(x => x.Id, document.Id);
        var result = await collection.ReplaceOneAsync(
            filter,
            document,
            new ReplaceOptions { IsUpsert = true },
            shutdown.Token);

        if (!result.IsAcknowledged)
            throw new InvalidOperationException("MongoDB did not acknowledge the write.");

        // Commit the next offset only after the MongoDB write succeeds.
        // If commit fails, exit and replay the uncommitted message on restart.
        consumer.Commit(message);

        string operation = result.UpsertedId is not null ? "INSERT"
            : result.ModifiedCount > 0 ? "UPDATE" : "UNCHANGED";
        Console.WriteLine(
            $"[{operation}] id={document.Id} | {document.Name} | " +
            $"partition={message.Partition.Value}, offset={message.Offset.Value} | committed");
    }
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
{
    // Graceful shutdown.
}
catch (Exception ex)
{
    // Stop instead of skipping a failed message and committing a later offset.
    Console.Error.WriteLine($"Consumer stopped on error: {ex.Message}");
    Console.Error.WriteLine("Fix the issue and restart Consumer to replay uncommitted messages.");
    return 1;
}
finally
{
    consumer.Close();
}

Console.WriteLine("Consumer stopped.");
return 0;
