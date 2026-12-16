using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CareLoop.PatientApi.Infrastructure;

// dotnet ef builds the model from here, so adding a migration needs neither service configuration nor a database.
internal sealed class DesignTimeDbFactory : IDesignTimeDbContextFactory<PatientApiDb>
{
    public PatientApiDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PatientApiDb>();
        CareLoopService.UseDatabase(options, "Host=design-time");
        return new PatientApiDb(options.Options);
    }
}
