using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventHorizon.Infrastructure.Persistence.Configurations;

public sealed class AlertEventConfiguration : IEntityTypeConfiguration<AlertEvent>
{
    public void Configure(EntityTypeBuilder<AlertEvent> builder)
    {
        builder.ToTable("AlertEvents");

        builder.HasKey(ae => new { ae.AlertId, ae.EventId });

        builder.HasOne(ae => ae.Alert)
            .WithMany(a => a.AlertLinks)
            .HasForeignKey(ae => ae.AlertId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ae => ae.Event)
            .WithMany(e => e.AlertLinks)
            .HasForeignKey(ae => ae.EventId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
