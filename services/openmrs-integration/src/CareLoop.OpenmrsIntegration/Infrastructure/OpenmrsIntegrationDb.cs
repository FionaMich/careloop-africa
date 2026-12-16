using CareLoop.OpenmrsIntegration.Domain;
using CareLoop.Platform.Data;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.OpenmrsIntegration.Infrastructure;

public sealed class OpenmrsIntegrationDb(DbContextOptions<OpenmrsIntegrationDb> options) : CareLoopDbContext(options)
{
    public DbSet<PollCursor> Cursors => Set<PollCursor>();
    public DbSet<SeenResource> Seen => Set<SeenResource>();
    public DbSet<PatientSummary> Patients => Set<PatientSummary>();
    public DbSet<ObservationSummary> Observations => Set<ObservationSummary>();
    public DbSet<ReferralSummary> Referrals => Set<ReferralSummary>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<PollCursor>().HasKey(c => c.ResourceType);
        modelBuilder.Entity<SeenResource>().HasKey(s => new { s.ResourceType, s.Id });
        modelBuilder.Entity<PatientSummary>(e => { e.HasKey(p => p.PatientRef); e.HasIndex(p => p.CommunityRef); });
        modelBuilder.Entity<ObservationSummary>(e => { e.HasKey(o => o.ObservationRef); e.HasIndex(o => new { o.PatientRef, o.EffectiveAt }); e.Property(o => o.Value).HasPrecision(14, 3); });
        modelBuilder.Entity<ReferralSummary>(e => { e.HasKey(r => r.ReferralRef); e.HasIndex(r => r.PatientRef); });
    }
}
