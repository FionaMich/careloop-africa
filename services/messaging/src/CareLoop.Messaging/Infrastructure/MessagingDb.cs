using CareLoop.Messaging.Domain;
using CareLoop.Platform.Data;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Messaging.Infrastructure;

public sealed class MessagingDb(DbContextOptions<MessagingDb> options) : CareLoopDbContext(options), IDataProtectionKeyContext
{
    public DbSet<Consent> Consents => Set<Consent>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<GatewayOutbox> Gateway => Set<GatewayOutbox>();
    public DbSet<UssdSession> UssdSessions => Set<UssdSession>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Reward> Rewards => Set<Reward>();
    public DbSet<CareCall> Calls => Set<CareCall>();
    public DbSet<ChatMessage> Chats => Set<ChatMessage>();
    public DbSet<ApprovalCode> ApprovalCodes => Set<ApprovalCode>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Consent>(e =>
        {
            e.HasKey(c => c.PatientRef);
            e.HasIndex(c => c.PhoneHash);
            e.Property(c => c.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(c => c.Language).HasMaxLength(5);
        });
        modelBuilder.Entity<Message>(e =>
        {
            e.Property(m => m.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(m => new { m.PatientRef, m.CreatedAt });
            e.HasIndex(m => m.LoopId);
        });
        modelBuilder.Entity<GatewayOutbox>(e =>
        {
            e.HasIndex(g => g.PhoneHash);
            e.HasIndex(g => g.ProviderMessageId);
        });
        modelBuilder.Entity<UssdSession>(e => e.HasKey(s => s.SessionId));
        modelBuilder.Entity<Campaign>(e => e.Property(c => c.Status).HasConversion<string>().HasMaxLength(10));
        modelBuilder.Entity<Reward>(e =>
        {
            e.Property(r => r.Kind).HasConversion<string>().HasMaxLength(10);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(10);
            e.Property(r => r.Amount).HasPrecision(12, 2);
            e.HasIndex(r => new { r.LoopId, r.Kind }).IsUnique();
            e.HasIndex(r => r.ProviderRequestId);
        });
        modelBuilder.Entity<CareCall>(e =>
        {
            e.Property(c => c.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(c => new { c.PatientRef, c.Status });
            e.HasIndex(c => c.ProviderSessionId);
        });
        modelBuilder.Entity<ChatMessage>(e =>
        {
            e.Property(c => c.Direction).HasConversion<string>().HasMaxLength(3);
            e.HasIndex(c => new { c.PatientRef, c.CreatedAt });
        });
        modelBuilder.Entity<ApprovalCode>(e => e.HasIndex(a => new { a.Purpose, a.CreatedAt }));
    }
}
