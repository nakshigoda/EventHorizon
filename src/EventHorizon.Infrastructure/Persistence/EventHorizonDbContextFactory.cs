using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EventHorizon.Infrastructure.Persistence;

public sealed class EventHorizonDbContextFactory : IDesignTimeDbContextFactory<EventHorizonDbContext>
{
    public EventHorizonDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<EventHorizonDbContext>();
        DatabaseConfigurationHelper.ConfigureDbContext(optionsBuilder);
        return new EventHorizonDbContext(optionsBuilder.Options);
    }
}
