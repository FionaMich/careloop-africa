using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CareLoop.Community.Infrastructure;

// dotnet ef builds the model from here, so adding a migration needs neither service configuration nor a database.
internal sealed class DesignTimeDbFactory : IDesignTimeDbContextFactory<CommunityDb>
{
    public CommunityDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CommunityDb>();
        CareLoopService.UseDatabase(options, "Host=design-time");
        return new CommunityDb(options.Options);
    }
}
