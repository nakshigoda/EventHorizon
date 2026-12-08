using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Options;

public sealed class DemoSeedOptions
{
    public const string SectionName = "DemoAuth";

    public bool Enabled { get; set; }
    public List<DemoUserSeed> Users { get; set; } = [];
}

public sealed class DemoUserSeed
{
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Viewer;
}
