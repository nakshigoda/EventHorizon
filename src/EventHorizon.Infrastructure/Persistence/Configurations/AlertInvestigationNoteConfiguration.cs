using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventHorizon.Infrastructure.Persistence.Configurations;

public sealed class AlertInvestigationNoteConfiguration : IEntityTypeConfiguration<AlertInvestigationNote>
{
    public void Configure(EntityTypeBuilder<AlertInvestigationNote> builder)
    {
        builder.ToTable("AlertInvestigationNotes");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.AuthorUsername)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(n => n.Content)
            .IsRequired()
            .HasMaxLength(2000);

        builder.HasOne(n => n.Alert)
            .WithMany(a => a.InvestigationNotes)
            .HasForeignKey(n => n.AlertId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => new { n.AlertId, n.CreatedAt })
            .HasDatabaseName("IX_AlertInvestigationNotes_AlertId_CreatedAt");
    }
}
