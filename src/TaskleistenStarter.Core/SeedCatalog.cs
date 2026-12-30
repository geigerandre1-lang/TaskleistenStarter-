using System.Reflection;
using System.Text.Json;

namespace TaskleistenStarter.Core;

public static class SeedCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyList<ProfileConfig> All()
    {
        var assembly = typeof(SeedCatalog).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var list = new List<ProfileConfig>();
        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null)
            {
                continue;
            }

            var config = JsonSerializer.Deserialize<ProfileConfig>(stream, JsonOptions);
            if (config is not null)
            {
                config.ProfileId = AppPaths.SanitizeProfileId(config.ProfileId);
                list.Add(config);
            }
        }

        return list;
    }

    public static ProfileConfig? TryCreate(string profileId)
    {
        var id = AppPaths.SanitizeProfileId(profileId);
        return All().FirstOrDefault(p => p.ProfileId == id)?.Clone();
    }
}
