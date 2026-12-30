namespace TaskleistenStarter.Core;

public sealed class ProfileConfig
{
    public int SchemaVersion { get; set; } = 1;
    public string ProfileId { get; set; } = "standard";
    public string DisplayName { get; set; } = "Taskleisten-Starter";
    public string IconPath { get; set; } = "";
    public bool AllowUnlistedAdministratorStart { get; set; }
    public List<LauncherEntry> Entries { get; set; } = new();

    public ProfileConfig Clone()
    {
        return new ProfileConfig
        {
            SchemaVersion = SchemaVersion,
            ProfileId = ProfileId,
            DisplayName = DisplayName,
            IconPath = IconPath,
            AllowUnlistedAdministratorStart = AllowUnlistedAdministratorStart,
            Entries = Entries.Select(e => e.Clone()).ToList()
        };
    }
}

public sealed class LauncherEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Description { get; set; } = "";
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string WorkingDirectory { get; set; } = "";
    public string IconPath { get; set; } = "";
    public bool StartAsAdministrator { get; set; }
    public bool AllowNormalStart { get; set; } = true;
    public bool AllowAdministratorStart { get; set; } = true;

    public LauncherEntry Clone()
    {
        return new LauncherEntry
        {
            Id = Id,
            Description = Description,
            Path = Path,
            Arguments = Arguments,
            WorkingDirectory = WorkingDirectory,
            IconPath = IconPath,
            StartAsAdministrator = StartAsAdministrator,
            AllowNormalStart = AllowNormalStart,
            AllowAdministratorStart = AllowAdministratorStart
        };
    }
}

public sealed record LaunchTarget
{
    public required string FileName { get; init; }
    public string Arguments { get; init; } = "";
    public string WorkingDirectory { get; init; } = "";
    public string OriginalPath { get; init; } = "";
}

public sealed class AdminLaunchRequest
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ProfileId { get; set; } = "";
    public string? EntryId { get; set; }
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string WorkingDirectory { get; set; } = "";
    public bool Unlisted { get; set; }
    public DateTimeOffset RequestedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AdminLaunchResult
{
    public string Id { get; set; } = "";
    public bool Ok { get; set; }
    public string Error { get; set; } = "";
}

public enum AdminHelperState
{
    NotInstalled,
    Ready,
    HelperMissing,
    AccessDenied,
    WrongAccount
}

public sealed class ProfileSummary
{
    public required string ProfileId { get; init; }
    public required string DisplayName { get; init; }
    public string IconPath { get; init; } = "";
}
