using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CareLoop.Messaging.Infrastructure;

// dotnet ef builds the model from here, so adding a migration needs neither service configuration nor a database.
internal sealed class DesignTimeDbFactory : IDesignTimeDbContextFactory<MessagingDb>
{
    public MessagingDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MessagingDb>();
        CareLoopService.UseDatabase(options, "Host=design-time");
        return new MessagingDb(options.Options);
    }
}
