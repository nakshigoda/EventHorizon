using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventHorizon.Infrastructure.Persistence.Configurations;

public sealed class ProcessingAttemptConfiguration : IEntityTypeConfiguration<ProcessingAttempt>
{
    public void Configure(EntityTypeBuilder<ProcessingAttempt> builder)
    {
        builder.ToTable("ProcessingAttempts");

        builder.HasKey(pa => pa.Id);

        builder.Property(pa => pa.Outcome)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(pa => pa.ErrorMessage)
            .HasMaxLength(2000);

        builder.Property(pa => pa.WorkerInstance)
            .IsRequired()
            .HasMaxLength(128);

        builder.HasOne(pa => pa.Event)
            .WithMany(e => e.ProcessingAttempts)
            .HasForeignKey(pa => pa.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(pa => new { pa.EventId, pa.AttemptNumber })
            .IsUnique()
            .HasDatabaseName("IX_ProcessingAttempts_EventId_AttemptNumber");
    }
}
