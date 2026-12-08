namespace EventHorizon.Domain.Entities;

public sealed class AlertInvestigationNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AlertId { get; set; }
    public SecurityAlert Alert { get; set; } = null!;

    public Guid? AuthorUserId { get; set; }
    public string AuthorUsername { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
