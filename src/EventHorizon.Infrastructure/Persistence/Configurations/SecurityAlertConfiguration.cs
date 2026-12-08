using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventHorizon.Infrastructure.Persistence.Configurations;

public sealed class SecurityAlertConfiguration : IEntityTypeConfiguration<SecurityAlert>
{
    public void Configure(EntityTypeBuilder<SecurityAlert> builder)
    {
        builder.ToTable("SecurityAlerts");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(a => a.Description)
            .IsRequired()
            .HasMaxLength(2000);

        builder.Property(a => a.Severity)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.Fingerprint)
            .HasMaxLength(256);

        builder.Property(a => a.ResolutionNotes)
            .HasMaxLength(2000);

        builder.HasOne(a => a.Rule)
            .WithMany(r => r.Alerts)
            .HasForeignKey(a => a.RuleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.TriggeringEvent)
            .WithMany(e => e.TriggeredAlerts)
            .HasForeignKey(a => a.TriggeringEventId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(a => new { a.Status, a.Severity, a.CreatedAt })
            .HasDatabaseName("IX_SecurityAlerts_Status_Severity_CreatedAt");

        builder.HasIndex(a => new { a.RuleId, a.Fingerprint, a.CreatedAt })
            .HasDatabaseName("IX_SecurityAlerts_Rule_Fingerprint");
    }
}
