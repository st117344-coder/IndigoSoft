using Microsoft.EntityFrameworkCore;

namespace MarketPulse.Infrastructure.Persistence;

public class TickDbContext : DbContext
{
    public TickDbContext(DbContextOptions<TickDbContext> options) : base(options)
    {
    }

    public DbSet<TickEntity> Ticks => Set<TickEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var t = modelBuilder.Entity<TickEntity>();
        t.ToTable("ticks");
        t.HasKey(x => x.Id);

        t.Property(x => x.Id).HasColumnName("id");
        t.Property(x => x.Source).HasColumnName("source").HasMaxLength(64).IsRequired();
        t.Property(x => x.Ticker).HasColumnName("ticker").HasMaxLength(32).IsRequired();
        t.Property(x => x.Price).HasColumnName("price").HasPrecision(18, 8);
        t.Property(x => x.Volume).HasColumnName("volume").HasPrecision(18, 8);
        t.Property(x => x.TickTime).HasColumnName("tick_time").IsRequired();
        t.Property(x => x.ReceivedAt).HasColumnName("received_at").IsRequired();

        t.HasIndex(x => new { x.Source, x.Ticker, x.TickTime });
    }
}
