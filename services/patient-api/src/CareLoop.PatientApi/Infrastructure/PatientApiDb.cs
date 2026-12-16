using CareLoop.PatientApi.Domain;
using CareLoop.Platform.Data;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.PatientApi.Infrastructure;

public sealed class PatientApiDb(DbContextOptions<PatientApiDb> options) : CareLoopDbContext(options)
{
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<SignInCode> SignInCodes => Set<SignInCode>();
    public DbSet<PatientItem> Items => Set<PatientItem>();
    public DbSet<ClientEvent> ClientEvents => Set<ClientEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Device>(e =>
        {
            e.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(d => d.TokenHash).IsUnique();
            e.HasIndex(d => d.PatientRef);
        });
        modelBuilder.Entity<SignInCode>(e => e.HasKey(c => c.PhoneHash));
        modelBuilder.Entity<PatientItem>(e => e.HasIndex(i => new { i.PatientRef, i.Kind, i.Ref }).IsUnique());
        modelBuilder.Entity<ClientEvent>(e => e.HasKey(c => c.ClientId));
    }
}
