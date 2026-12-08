using EventHorizon.Application.Detection;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Persistence;

public interface IDetectionRuleSeeder
{
    Task EnsureDefaultRulesAsync(CancellationToken cancellationToken = default);
}

public sealed class DetectionRuleSeeder(EventHorizonDbContext dbContext) : IDetectionRuleSeeder
{
    public async Task EnsureDefaultRulesAsync(CancellationToken cancellationToken = default)
    {
        var existingNames = await dbContext.DetectionRules
            .AsNoTracking()
            .Select(r => r.Name)
            .ToListAsync(cancellationToken);

        var nameSet = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        var defaults = DefaultDetectionRules.CreateDefaults();
        var missing = defaults.Where(r => !nameSet.Contains(r.Name)).ToList();

        if (missing.Count == 0)
            return;

        dbContext.DetectionRules.AddRange(missing);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
