using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EnergyMonitor.Api.Data;

public enum Resolution { Minute = 0, Hour = 1, Day = 2 }

/// <summary>
/// Aggregated energy bucket. Powers in W, energies in Wh.
/// Sign convention: GridW &gt; 0 = import from grid, &lt; 0 = export to grid. LoadW = GridW + PvW.
/// Start is UTC; Day buckets start at local (plant time zone) midnight.
/// </summary>
public class EnergyBucket
{
    public Resolution Resolution { get; set; }
    public DateTime Start { get; set; }
    public double AvgGridW { get; set; }
    public double AvgPvW { get; set; }
    public double AvgLoadW { get; set; }
    public double MaxLoadW { get; set; }
    public double ImportWh { get; set; }
    public double ExportWh { get; set; }
    public double PvWh { get; set; }
    public double LoadWh { get; set; }
    public double SelfConsumedWh { get; set; }
    /// <summary>Seconds of data covered by this bucket (used for weighted averages when merging).</summary>
    public double Seconds { get; set; }
}

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<EnergyBucket> Buckets => Set<EnergyBucket>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<EnergyBucket>(e =>
        {
            e.ToTable("energy_buckets");
            e.HasKey(b => new { b.Resolution, b.Start });
            e.Property(b => b.Start).HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        });
    }
}
