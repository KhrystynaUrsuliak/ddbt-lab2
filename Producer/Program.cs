using System.Text.Json;
using Confluent.Kafka;
using DdbtLab2.Configuration;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Producer.Data;

var password = LocalSettings.Get("POSTGRES_PASSWORD");
if (string.IsNullOrEmpty(password))
{
    Console.Error.WriteLine("Set POSTGRES_PASSWORD in .env or the local environment.");
    return 1;
}

var connectionString = new NpgsqlConnectionStringBuilder
{
    Host = "127.0.0.1",
    Port = 15432,
    Database = "ddbt_lab2",
    Username = "labuser",
    Password = password
}.ConnectionString;

var options = new DbContextOptionsBuilder<InstrumentDbContext>()
    .UseNpgsql(connectionString)
    .Options;

const string topic = "instruments";
var kafkaConfig = new ProducerConfig
{
    BootstrapServers = "127.0.0.1:9092",
    BrokerAddressFamily = BrokerAddressFamily.V4,
    Acks = Acks.All,
    EnableIdempotence = true,
    MessageTimeoutMs = 10000
};

using var producer = new ProducerBuilder<int, string>(kafkaConfig).Build();
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
};

var lastProcessed = new Dictionary<int, DateTime>();
var pollingInterval = TimeSpan.FromSeconds(5);

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    shutdown.Cancel();
};

Console.WriteLine("Producer started. Polling every 5 seconds. Press Ctrl+C to stop.");
Console.WriteLine($"Kafka topic: {topic}");

try
{
    while (!shutdown.IsCancellationRequested)
    {
        try
        {
            await using var db = new InstrumentDbContext(options);

            var instruments = await db.Instruments
                .AsNoTracking()
                .OrderBy(x => x.UpdatedAt)
                .ThenBy(x => x.Id)
                .ToListAsync(shutdown.Token);

            int changes = 0;

            foreach (var instrument in instruments)
            {
                shutdown.Token.ThrowIfCancellationRequested();

                bool known = lastProcessed.TryGetValue(instrument.Id, out var previousUpdatedAt);
                if (known && previousUpdatedAt == instrument.UpdatedAt)
                    continue;

                string operation = known ? "UPDATE" : "NEW";
                string json = JsonSerializer.Serialize(instrument, jsonOptions);

                var result = await producer.ProduceAsync(
                    topic,
                    new Message<int, string>
                    {
                        Key = instrument.Id,
                        Value = json
                    },
                    shutdown.Token);

                if (result.Status != PersistenceStatus.Persisted)
                    throw new InvalidOperationException("Kafka did not confirm persistence.");

                // Only remember a record after Kafka confirms successful delivery.
                lastProcessed[instrument.Id] = instrument.UpdatedAt;
                changes++;

                Console.WriteLine(
                    $"[{operation}] Published key={instrument.Id}, " +
                    $"partition={result.Partition.Value}, offset={result.Offset.Value}");
                Console.WriteLine(json);
            }

            if (changes > 0)
                Console.WriteLine($"Poll complete. Read: {instruments.Count}; published: {changes}.");
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Polling/publishing failed: {ex.Message}. Retrying in 5 seconds.");
        }

        await Task.Delay(pollingInterval, shutdown.Token);
    }
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
{
    // Normal shutdown requested by the user.
}

Console.WriteLine("Producer stopped.");
return 0;
