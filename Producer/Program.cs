using Microsoft.EntityFrameworkCore;
using Npgsql;
using Producer.Data;

Console.WriteLine("Producer started.");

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

try
{
    await using var db = new InstrumentDbContext(options);

    var instruments = await db.Instruments
        .AsNoTracking()
        .OrderBy(x => x.Id)
        .ToListAsync();

    Console.WriteLine($"PostgreSQL connection successful. Records: {instruments.Count}");
    foreach (var instrument in instruments)
    {
        Console.WriteLine(
            $"{instrument.Id} | {instrument.Isin} | {instrument.Name} | " +
            $"{instrument.InstrumentType} | {instrument.Currency} | {instrument.UpdatedAt:O}");
    }
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Producer failed to read PostgreSQL: {ex.Message}");
    return 1;
}
