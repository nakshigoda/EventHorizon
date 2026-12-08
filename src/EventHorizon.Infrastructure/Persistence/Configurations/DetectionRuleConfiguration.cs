using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventHorizon.Infrastructure.Persistence.Configurations;

public sealed class DetectionRuleConfiguration : IEntityTypeConfiguration<DetectionRule>
{
    public void Configure(EntityTypeBuilder<DetectionRule> builder)
    {
        builder.ToTable("DetectionRules");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(r => r.Description)
            .IsRequired()
            .HasMaxLength(512);

        builder.Property(r => r.ConditionType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(r => r.EventTypePattern)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(r => r.SourcePattern)
            .HasMaxLength(128);

        builder.Property(r => r.MinimumSeverity)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(r => r.GroupByField)
            .HasMaxLength(64);

        builder.Property(r => r.MatchField)
            .HasMaxLength(64);

        builder.Property(r => r.MatchPattern)
            .HasMaxLength(256);

        builder.Property(r => r.ResultingSeverity)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(r => r.Name)
            .IsUnique()
            .HasDatabaseName("UX_DetectionRules_Name");

        builder.HasIndex(r => r.IsEnabled)
            .HasDatabaseName("IX_DetectionRules_IsEnabled");
    }
}
