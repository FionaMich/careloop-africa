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
    }
}
