using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CareLoop.OpenmrsIntegration.Infrastructure;

// dotnet ef builds the model from here, so adding a migration needs neither service configuration nor a database.
internal sealed class DesignTimeDbFactory : IDesignTimeDbContextFactory<OpenmrsIntegrationDb>
{
    public OpenmrsIntegrationDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<OpenmrsIntegrationDb>();
        CareLoopService.UseDatabase(options, "Host=design-time");
        return new OpenmrsIntegrationDb(options.Options);
    }
}
