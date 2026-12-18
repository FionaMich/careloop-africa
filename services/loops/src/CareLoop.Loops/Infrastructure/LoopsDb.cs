using System.Text.Json;
using CareLoop.Loops.Domain;
using CareLoop.Loops.Summary;
using CareLoop.Platform.Data;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Loops.Infrastructure;

public sealed class LoopsDb(DbContextOptions<LoopsDb> options) : CareLoopDbContext(options)
{
    public DbSet<Loop> Loops => Set<Loop>();
    public DbSet<Expectation> Expectations => Set<Expectation>();
    public DbSet<PendingClosure> PendingClosures => Set<PendingClosure>();
    public DbSet<Rule> Rules => Set<Rule>();
    public DbSet<LoopSummaryRecord> Summaries => Set<LoopSummaryRecord>();
    public DbSet<AiEvent> AiEvents => Set<AiEvent>();
    public DbSet<StallReviewRecord> StallReviews => Set<StallReviewRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Loop>(e =>
        {
            e.Property(l => l.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(l => l.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(l => l.OwnerRole).HasConversion<string>().HasMaxLength(12);
            e.Property(l => l.CloseReason).HasConversion<string>().HasMaxLength(20);
            e.Property(l => l.PatientRef).HasMaxLength(64);
            e.Property(l => l.CommunityRef).HasMaxLength(64);
            e.Property(l => l.SourceRef).HasMaxLength(128);
            e.Property(l => l.ReasonCode).HasMaxLength(40);
            e.Property(l => l.TriggerValue).HasMaxLength(40);
            e.Property(l => l.EvidenceRef).HasMaxLength(128);
            e.Property(l => l.Market).HasMaxLength(4);
            e.Property(l => l.Version).IsConcurrencyToken();
            e.Property(l => l.Steps).HasColumnType("jsonb").HasConversion(
                s => JsonSerializer.Serialize(s, JsonSerializerOptions.Default),
                s => JsonSerializer.Deserialize<List<LoopStep>>(s, JsonSerializerOptions.Default) ?? new List<LoopStep>(),
                new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<IReadOnlyList<LoopStep>>((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, (h, s) => HashCode.Combine(h, s)), v => v.ToList()));
            e.HasIndex(l => new { l.SourceRef, l.Type }).IsUnique();
            e.HasIndex(l => new { l.PatientRef, l.Status });
            e.HasIndex(l => l.CommunityRef);
        });
        modelBuilder.Entity<Expectation>(e =>
        {
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.PatientRef, x.Kind, x.SourceRef }).IsUnique();
        });
        modelBuilder.Entity<PendingClosure>(e =>
        {
            e.HasKey(p => p.SourceRef);
            e.Property(p => p.Reason).HasConversion<string>().HasMaxLength(20);
        });
        modelBuilder.Entity<Rule>(e =>
        {
            e.HasKey(r => r.Key);
            e.Property(r => r.Value).HasPrecision(12, 2);
        });
        modelBuilder.Entity<LoopSummaryRecord>(e =>
        {
            e.Property(s => s.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(s => s.Lines).HasColumnType("jsonb").HasConversion(
                s => JsonSerializer.Serialize(s, JsonSerializerOptions.Default),
                s => JsonSerializer.Deserialize<List<SummaryLine>>(s, JsonSerializerOptions.Default) ?? new List<SummaryLine>(),
                new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<IReadOnlyList<SummaryLine>>((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, (h, s) => HashCode.Combine(h, s)), v => v.ToList()));
            e.HasIndex(s => s.PatientRef);
        });
        modelBuilder.Entity<AiEvent>(e =>
        {
            e.Property(a => a.Decision).HasMaxLength(20);
            e.Property(a => a.CostUsd).HasPrecision(12, 6);
            e.HasIndex(a => a.At);
        });
        modelBuilder.Entity<StallReviewRecord>(e =>
        {
            e.Property(s => s.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(s => s.ProposedAction).HasMaxLength(24);
            e.Property(s => s.RuleKey).HasMaxLength(40);
            e.Property(s => s.RuleProposedValue).HasPrecision(12, 2);
            e.Property(s => s.Why).HasMaxLength(400);
            e.Property(s => s.RuleWhy).HasMaxLength(400);
            e.HasIndex(s => s.LoopId);
        });
    }
}
