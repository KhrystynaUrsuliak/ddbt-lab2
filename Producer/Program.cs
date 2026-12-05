using Microsoft.EntityFrameworkCore;
using Npgsql;
using Producer.Data;

var password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD");
if (string.IsNullOrEmpty(password))
{
    Console.Error.WriteLine("Set POSTGRES_PASSWORD in the local terminal before starting Producer.");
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

var lastProcessed = new Dictionary<int, DateTime>();
var pollingInterval = TimeSpan.FromSeconds(5);

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    shutdown.Cancel();
};

Console.WriteLine("Producer started. Polling every 5 seconds. Press Ctrl+C to stop.");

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
                Console.WriteLine(
                    $"[{operation}] {instrument.Id} | {instrument.Isin} | {instrument.Name} | " +
                    $"{instrument.InstrumentType} | {instrument.Currency} | {instrument.UpdatedAt:O}");

                // In the next stage, mark a record only after Kafka confirms delivery.
                lastProcessed[instrument.Id] = instrument.UpdatedAt;
                changes++;
            }

            Console.WriteLine($"Poll complete. Read: {instruments.Count}; changes: {changes}.");
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Polling failed: {ex.Message}. Retrying in 5 seconds.");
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
