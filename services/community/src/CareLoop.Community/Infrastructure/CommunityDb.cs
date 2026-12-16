using CareLoop.Community.Domain;
using CareLoop.Platform.Data;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Community.Infrastructure;

public sealed class CommunityDb(DbContextOptions<CommunityDb> options) : CareLoopDbContext(options)
{
    public DbSet<FollowUpTask> Tasks => Set<FollowUpTask>();
    public DbSet<Referral> Referrals => Set<Referral>();
    public DbSet<Assignment> Assignments => Set<Assignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<FollowUpTask>(e =>
        {
            e.Property(t => t.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(t => new { t.ChpRef, t.Status, t.DueOn });
            e.HasIndex(t => t.LoopId);
        });
        modelBuilder.Entity<Referral>(e => e.HasKey(r => r.ReferralRef));
        modelBuilder.Entity<Assignment>(e => e.HasKey(a => a.PatientRef));
    }
}
