using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventHorizon.Infrastructure.Persistence.Configurations;

public sealed class AlertHistoryEntryConfiguration : IEntityTypeConfiguration<AlertHistoryEntry>
{
    public void Configure(EntityTypeBuilder<AlertHistoryEntry> builder)
    {
        builder.ToTable("AlertHistoryEntries");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.Action)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(h => h.FromStatus)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(h => h.ToStatus)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(h => h.ActorUsername)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(h => h.Details)
            .HasMaxLength(1000);

        builder.HasOne(h => h.Alert)
            .WithMany(a => a.HistoryEntries)
            .HasForeignKey(h => h.AlertId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(h => new { h.AlertId, h.CreatedAt })
            .HasDatabaseName("IX_AlertHistoryEntries_AlertId_CreatedAt");
    }
}
