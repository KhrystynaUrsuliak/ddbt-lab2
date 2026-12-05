using Microsoft.EntityFrameworkCore;
using Producer.Models;

namespace Producer.Data;

public sealed class InstrumentDbContext(DbContextOptions<InstrumentDbContext> options)
    : DbContext(options)
{
    public DbSet<Instrument> Instruments => Set<Instrument>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Instrument>();
        entity.ToTable("instruments", "public");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id).HasColumnName("id");
        entity.Property(x => x.Isin).HasColumnName("isin").HasMaxLength(12);
        entity.Property(x => x.Name).HasColumnName("name").HasMaxLength(255);
        entity.Property(x => x.InstrumentType).HasColumnName("instrument_type").HasMaxLength(50);
        entity.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3);
        entity.Property(x => x.UpdatedAt).HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");
    }
}
