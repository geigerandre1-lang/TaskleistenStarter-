using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskleistenStarter.Core;

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public ConfigStore(string rootDirectory)
    {
        RootDirectory = rootDirectory ?? throw new ArgumentNullException(nameof(rootDirectory));
    }

    public string RootDirectory { get; }

    public static ConfigStore CreateDefault() => new(AppPaths.DefaultRoot);

    public ProfileConfig Load(string profileId)
    {
        var id = AppPaths.SanitizeProfileId(profileId);
        var file = AppPaths.ConfigFile(RootDirectory, id);
        if (!File.Exists(file))
        {
            var created = SeedCatalog.TryCreate(id) ?? new ProfileConfig
            {
                ProfileId = id,
                DisplayName = id
            };
            Save(created);
            return created;
        }

        var json = File.ReadAllText(file);
        var repaired = ConfigJsonRepair.RepairWindowsPathStrings(json);
        ProfileConfig? config;
        try
        {
            config = Deserialize(repaired, file);
        }
        catch (InvalidDataException) when (!string.Equals(repaired, json, StringComparison.Ordinal))
        {
            config = Deserialize(json, file);
            repaired = json;
        }

        Normalize(config, id);
        if (!string.Equals(repaired, json, StringComparison.Ordinal))
        {
            Save(config);
        }

        return config;
    }

    public void Save(ProfileConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Normalize(config, AppPaths.SanitizeProfileId(config.ProfileId));
        var dir = AppPaths.ProfileDirectory(RootDirectory, config.ProfileId);
        Directory.CreateDirectory(dir);
        var file = AppPaths.ConfigFile(RootDirectory, config.ProfileId);
        var tmp = file + ".tmp";
        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(tmp, json);
        File.Copy(tmp, file, overwrite: true);
        File.Delete(tmp);
    }

    public bool Exists(string profileId) =>
        File.Exists(AppPaths.ConfigFile(RootDirectory, AppPaths.SanitizeProfileId(profileId)));

    public IReadOnlyList<ProfileSummary> ListProfiles()
    {
        var dir = AppPaths.ProfilesDirectory(RootDirectory);
        if (!Directory.Exists(dir))
        {
            return Array.Empty<ProfileSummary>();
        }

        var list = new List<ProfileSummary>();
        foreach (var profileDir in Directory.GetDirectories(dir))
        {
            var id = Path.GetFileName(profileDir);
            var file = Path.Combine(profileDir, "config.json");
            if (!File.Exists(file))
            {
                continue;
            }

            try
            {
                var config = Load(id);
                list.Add(new ProfileSummary
                {
                    ProfileId = config.ProfileId,
                    DisplayName = config.DisplayName,
                    IconPath = config.IconPath
                });
            }
            catch (Exception)
            {
                list.Add(new ProfileSummary
                {
                    ProfileId = id,
                    DisplayName = id + " (ungültig)"
                });
            }
        }

        return list
            .OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public void EnsureSeedProfiles()
    {
        Directory.CreateDirectory(AppPaths.ProfilesDirectory(RootDirectory));
        foreach (var seed in SeedCatalog.All())
        {
            if (!Exists(seed.ProfileId))
            {
                Save(seed);
            }
        }
    }

    public ProfileConfig CreateProfile(string profileId, string displayName)
    {
        var id = AppPaths.SanitizeProfileId(profileId);
        if (Exists(id))
        {
            throw new InvalidOperationException("Das Profil existiert bereits: " + id);
        }

        var config = new ProfileConfig
        {
            ProfileId = id,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim()
        };
        Save(config);
        return config;
    }

    private static ProfileConfig Deserialize(string json, string file)
    {
        try
        {
            return JsonSerializer.Deserialize<ProfileConfig>(json, JsonOptions)
                   ?? throw new InvalidDataException("Die Konfigurationsdatei ist leer: " + file);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Die Konfigurationsdatei ist ungültig: " + file + " (" + ex.Message + ")", ex);
        }
    }

    private static void Normalize(ProfileConfig config, string expectedId)
    {
        config.ProfileId = expectedId;
        if (string.IsNullOrWhiteSpace(config.DisplayName))
        {
            config.DisplayName = expectedId;
        }

        config.Entries ??= new List<LauncherEntry>();
        foreach (var entry in config.Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Id))
            {
                entry.Id = Guid.NewGuid().ToString("N");
            }

            entry.Description ??= "";
            entry.Path ??= "";
            entry.Arguments ??= "";
            entry.WorkingDirectory ??= "";
            entry.IconPath ??= "";
            if (!entry.AllowNormalStart && !entry.AllowAdministratorStart)
            {
                entry.AllowNormalStart = true;
            }
        }
    }
}
