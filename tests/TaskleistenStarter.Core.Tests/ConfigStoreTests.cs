using TaskleistenStarter.Core;
using Xunit;

namespace TaskleistenStarter.Core.Tests;

public sealed class ConfigStoreTests : IDisposable
{
    private readonly string _root;

    public ConfigStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "tls-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void SaveAndLoad_RoundtripsEntries()
    {
        var store = new ConfigStore(_root);
        var config = new ProfileConfig
        {
            ProfileId = "octoplant-1",
            DisplayName = "Octoplant 1",
            IconPath = @"C:\icons\octo.ico",
            AllowUnlistedAdministratorStart = false,
            Entries =
            {
                new LauncherEntry
                {
                    Id = "e1",
                    Description = "Octoplant Instanz 1",
                    Path = @"C:\Program Files\Octoplant\Octoplant.exe",
                    Arguments = "/instance:1",
                    IconPath = @"C:\icons\octo.ico",
                    StartAsAdministrator = false,
                    AllowNormalStart = true,
                    AllowAdministratorStart = true
                }
            }
        };

        store.Save(config);
        var loaded = store.Load("octoplant-1");

        Assert.Equal("octoplant-1", loaded.ProfileId);
        Assert.Equal("Octoplant 1", loaded.DisplayName);
        Assert.Equal(@"C:\icons\octo.ico", loaded.IconPath);
        Assert.False(loaded.AllowUnlistedAdministratorStart);
        Assert.Single(loaded.Entries);
        Assert.Equal("Octoplant Instanz 1", loaded.Entries[0].Description);
        Assert.Equal("/instance:1", loaded.Entries[0].Arguments);
        Assert.True(loaded.Entries[0].AllowAdministratorStart);
        Assert.True(File.Exists(AppPaths.ConfigFile(_root, "octoplant-1")));
    }

    [Fact]
    public void Profiles_AreIsolatedFromEachOther()
    {
        var store = new ConfigStore(_root);
        store.Save(new ProfileConfig
        {
            ProfileId = "octoplant-1",
            DisplayName = "Octoplant 1",
            Entries = { new LauncherEntry { Description = "Eins", Path = @"C:\a.exe" } }
        });
        store.Save(new ProfileConfig
        {
            ProfileId = "octoplant-2",
            DisplayName = "Octoplant 2",
            AllowUnlistedAdministratorStart = true,
            Entries = { new LauncherEntry { Description = "Zwei", Path = @"C:\b.exe" } }
        });

        var first = store.Load("octoplant-1");
        first.DisplayName = "Geändert";
        first.Entries[0].Path = @"C:\changed.exe";
        store.Save(first);

        var second = store.Load("octoplant-2");
        Assert.Equal("Octoplant 2", second.DisplayName);
        Assert.Equal(@"C:\b.exe", second.Entries[0].Path);
        Assert.True(second.AllowUnlistedAdministratorStart);

        var reloadedFirst = store.Load("octoplant-1");
        Assert.Equal("Geändert", reloadedFirst.DisplayName);
        Assert.Equal(@"C:\changed.exe", reloadedFirst.Entries[0].Path);
        Assert.NotEqual(
            AppPaths.ConfigFile(_root, "octoplant-1"),
            AppPaths.ConfigFile(_root, "octoplant-2"));
    }

    [Fact]
    public void EnsureSeedProfiles_CreatesThreeUseCasesWithoutOverwriting()
    {
        var store = new ConfigStore(_root);
        store.EnsureSeedProfiles();

        var ids = store.ListProfiles().Select(p => p.ProfileId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("octoplant-1", ids);
        Assert.Contains("octoplant-2", ids);
        Assert.Contains("octoplant-3", ids);
        Assert.Contains("octoplant-4", ids);
        Assert.Contains("tia-portal", ids);
        Assert.Contains("service", ids);

        var tia = store.Load("tia-portal");
        Assert.Equal(9, tia.Entries.Count);
        Assert.Contains(tia.Entries, e => e.Description.Contains("V14"));
        Assert.Contains(tia.Entries, e => e.Description.Contains("V21"));

        var service = store.Load("service");
        Assert.True(service.AllowUnlistedAdministratorStart);
        Assert.All(service.Entries, e => Assert.True(e.StartAsAdministrator));

        tia.DisplayName = "TIA angepasst";
        store.Save(tia);
        store.EnsureSeedProfiles();
        Assert.Equal("TIA angepasst", store.Load("tia-portal").DisplayName);
    }

    [Fact]
    public void Load_RepairsHandEditedWindowsPathAndRewritesValidJson()
    {
        var store = new ConfigStore(_root);
        var file = AppPaths.ConfigFile(_root, "octoplant-1");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, """
            {
              "schemaVersion": 1,
              "profileId": "octoplant-1",
              "displayName": "Octoplant 1",
              "iconPath": "",
              "allowUnlistedAdministratorStart": false,
              "entries": [
                {
                  "id": "octoplant-1-main",
                  "description": "Octoplant Instanz 1",
                  "path": "C:\Program Files\Octoplant\Octoplant.exe",
                  "arguments": "",
                  "workingDirectory": "C:\Program Files\Octoplant",
                  "iconPath": "",
                  "startAsAdministrator": false,
                  "allowNormalStart": true,
                  "allowAdministratorStart": true
                }
              ]
            }
            """);

        var loaded = store.Load("octoplant-1");
        Assert.Equal(@"C:\Program Files\Octoplant\Octoplant.exe", loaded.Entries[0].Path);
        Assert.Equal(@"C:\Program Files\Octoplant", loaded.Entries[0].WorkingDirectory);

        var rewritten = File.ReadAllText(file);
        Assert.Contains(@"C:\\Program Files\\Octoplant\\Octoplant.exe", rewritten);
        var again = store.Load("octoplant-1");
        Assert.Equal(@"C:\Program Files\Octoplant\Octoplant.exe", again.Entries[0].Path);
    }

    [Fact]
    public void Save_WritesEscapedWindowsPaths()
    {
        var store = new ConfigStore(_root);
        store.Save(new ProfileConfig
        {
            ProfileId = "octoplant-1",
            DisplayName = "Octoplant 1",
            Entries =
            {
                new LauncherEntry
                {
                    Description = "Octoplant",
                    Path = @"C:\Program Files\Octoplant\Octoplant.exe"
                }
            }
        });

        var json = File.ReadAllText(AppPaths.ConfigFile(_root, "octoplant-1"));
        Assert.Contains(@"C:\\Program Files\\Octoplant\\Octoplant.exe", json);
        Assert.Equal(@"C:\Program Files\Octoplant\Octoplant.exe", store.Load("octoplant-1").Entries[0].Path);
    }

    [Fact]
    public void Load_InvalidJson_NamesTheConfigFile()
    {
        var store = new ConfigStore(_root);
        store.Save(new ProfileConfig { ProfileId = "octoplant-2", DisplayName = "Octoplant 2" });
        var file = AppPaths.ConfigFile(_root, "octoplant-2");
        File.WriteAllText(file, "{ broken");

        var ex = Assert.Throws<InvalidDataException>(() => store.Load("octoplant-2"));
        Assert.Contains(file, ex.Message);
    }

    [Fact]
    public void SanitizeProfileId_NormalizesUnsafeNames()
    {
        Assert.Equal("tia-portal", AppPaths.SanitizeProfileId("TIA Portal"));
        Assert.Equal("octoplant-1", AppPaths.SanitizeProfileId("Octoplant 1"));
        Assert.Equal("standard", AppPaths.SanitizeProfileId("???"));
        Assert.Equal("standard", AppPaths.SanitizeProfileId(" "));
    }
}
