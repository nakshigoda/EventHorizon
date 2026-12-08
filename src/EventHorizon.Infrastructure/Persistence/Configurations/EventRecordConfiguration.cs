using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventHorizon.Infrastructure.Persistence.Configurations;

public sealed class EventRecordConfiguration : IEntityTypeConfiguration<EventRecord>
{
    public void Configure(EntityTypeBuilder<EventRecord> builder)
    {
        builder.ToTable("Events");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EventType)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(e => e.Source)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(e => e.Severity)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(e => e.Actor)
            .HasMaxLength(128);

        builder.Property(e => e.Target)
            .HasMaxLength(256);

        builder.Property(e => e.IpAddress)
            .HasMaxLength(64);

        builder.Property(e => e.CorrelationId)
            .HasMaxLength(128);

        builder.Property(e => e.PayloadJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ProcessingStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(e => e.ClaimedBy)
            .HasMaxLength(128);

        builder.Property(e => e.LastError)
            .HasMaxLength(2000);

        builder.Property(e => e.ConcurrencyToken)
            .IsConcurrencyToken();

        builder.HasIndex(e => new { e.ProcessingStatus, e.NextRetryAt, e.LockedUntil })
            .HasDatabaseName("IX_Events_ProcessingQueue");

        builder.HasIndex(e => e.OccurredAt)
            .HasDatabaseName("IX_Events_OccurredAt");

        builder.HasIndex(e => new { e.EventType, e.OccurredAt })
            .HasDatabaseName("IX_Events_EventType_OccurredAt");

        builder.HasIndex(e => e.IpAddress)
            .HasDatabaseName("IX_Events_IpAddress");

        builder.HasIndex(e => e.CorrelationId)
            .HasDatabaseName("IX_Events_CorrelationId");
    }
}
