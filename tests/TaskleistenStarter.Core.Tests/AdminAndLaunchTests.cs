using TaskleistenStarter.Core;
using Xunit;

namespace TaskleistenStarter.Core.Tests;

public sealed class AdminAndLaunchTests : IDisposable
{
    private readonly string _root;
    private readonly string _queue;

    public AdminAndLaunchTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "tls-admin-" + Guid.NewGuid().ToString("N"));
        _queue = Path.Combine(_root, "queue");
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
    public void AdminPolicy_AllowsConfiguredAdministratorEntry()
    {
        var config = SampleProfile();
        var request = new AdminLaunchRequest
        {
            ProfileId = config.ProfileId,
            EntryId = "cmd",
            Path = config.Entries[0].Path,
            Unlisted = false
        };

        AdminStartPolicy.EnsureAllowed(config, request);
    }

    [Fact]
    public void AdminPolicy_RejectsUnlistedWhenCheckboxOff()
    {
        var config = SampleProfile();
        config.AllowUnlistedAdministratorStart = false;
        var request = new AdminLaunchRequest
        {
            ProfileId = config.ProfileId,
            Path = @"C:\Windows\System32\notepad.exe",
            Unlisted = true
        };

        var ex = Assert.Throws<InvalidOperationException>(() => AdminStartPolicy.EnsureAllowed(config, request));
        Assert.Contains("nicht konfigurierte", ex.Message);
    }

    [Fact]
    public void AdminPolicy_AllowsUnlistedWhenCheckboxOn()
    {
        var config = SampleProfile();
        config.AllowUnlistedAdministratorStart = true;
        var request = new AdminLaunchRequest
        {
            ProfileId = config.ProfileId,
            Path = @"C:\Windows\System32\notepad.exe",
            Unlisted = true
        };

        AdminStartPolicy.EnsureAllowed(config, request);
    }

    [Fact]
    public void AdminPolicy_RejectsOtherProfile()
    {
        var config = SampleProfile();
        var request = new AdminLaunchRequest
        {
            ProfileId = "anderes-profil",
            EntryId = "cmd",
            Path = config.Entries[0].Path
        };

        Assert.Throws<InvalidOperationException>(() => AdminStartPolicy.EnsureAllowed(config, request));
    }

    [Fact]
    public void Queue_ProcessesAllowedRequestAndIsolatesProfiles()
    {
        var store = new ConfigStore(_root);
        store.Save(SampleProfile());
        store.Save(new ProfileConfig
        {
            ProfileId = "anderes-profil",
            DisplayName = "Anderes",
            Entries = { new LauncherEntry { Id = "x", Description = "X", Path = @"C:\Windows\System32\notepad.exe", AllowAdministratorStart = true } }
        });

        var queue = new AdminQueue(_queue);
        var allowed = new AdminLaunchRequest
        {
            ProfileId = "service",
            EntryId = "cmd",
            Path = @"C:\Windows\System32\cmd.exe"
        };
        var denied = new AdminLaunchRequest
        {
            ProfileId = "service",
            Path = @"C:\Windows\System32\notepad.exe",
            Unlisted = true
        };
        queue.Enqueue(allowed);
        queue.Enqueue(denied);

        var started = new List<string>();
        queue.ProcessPending(store, (request, _) => started.Add(request.Path));

        var allowedResult = queue.TryReadResult(allowed.Id);
        var deniedResult = queue.TryReadResult(denied.Id);
        Assert.NotNull(allowedResult);
        Assert.True(allowedResult!.Ok);
        Assert.NotNull(deniedResult);
        Assert.False(deniedResult!.Ok);
        Assert.Single(started);
        Assert.Equal(@"C:\Windows\System32\cmd.exe", started[0]);
    }

    [Fact]
    public void CommandLine_ReadsProfileArgument()
    {
        var parsed = CommandLine.Parse(new[] { "--profile", "Octoplant 2" });
        Assert.Equal("octoplant-2", parsed.ProfileId);

        var install = CommandLine.Parse(new[] { "--install-admin-helper", "--for-user", @"PC\Andre" });
        Assert.True(install.InstallAdminHelper);
        Assert.Equal(@"PC\Andre", install.ForUser);

        var withQueue = CommandLine.Parse(new[] { "--install-admin-helper", "--for-user", @"PC\Andre", "--queue", @"C:\Users\Andre\AppData\Local\TaskleistenStarter\admin-queue" });
        Assert.Equal(@"C:\Users\Andre\AppData\Local\TaskleistenStarter\admin-queue", withQueue.QueueDirectory);
    }

    [Fact]
    public void InteractiveUser_KeepsExplicitSignedInAccount()
    {
        var session = InteractiveUser.TryGetSessionAccount();
        Assert.False(string.IsNullOrWhiteSpace(session));
        Assert.Equal(session, InteractiveUser.ResolveForSetup(session));
        Assert.True(InteractiveUser.SameAccount(session!, InteractiveUser.CurrentAccount()));
    }

    [Fact]
    public void InteractiveUser_UsesSessionAccountWhenRequestIsMissing()
    {
        var session = InteractiveUser.TryGetSessionAccount();
        Assert.False(string.IsNullOrWhiteSpace(session));
        Assert.Equal(session, InteractiveUser.ResolveForSetup(null));
    }

    [Fact]
    public void ShortcutResolver_ReadsTargetFromLnk()
    {
        var lnk = Path.Combine(_root, "cmd.lnk");
        ShortcutFactory.Create(
            lnk,
            @"C:\Windows\System32\cmd.exe",
            "/k echo test",
            @"C:\Windows\System32",
            "CMD",
            @"C:\Windows\System32\cmd.exe",
            "TaskleistenStarter.Test");

        var target = ShortcutResolver.Resolve(lnk);
        Assert.Equal(@"C:\Windows\System32\cmd.exe", target.FileName, ignoreCase: true);
        Assert.Contains("/k echo test", target.Arguments);
    }

    private static ProfileConfig SampleProfile() => new()
    {
        ProfileId = "service",
        DisplayName = "Service-Programme",
        AllowUnlistedAdministratorStart = false,
        Entries =
        {
            new LauncherEntry
            {
                Id = "cmd",
                Description = "Eingabeaufforderung",
                Path = @"C:\Windows\System32\cmd.exe",
                AllowNormalStart = true,
                AllowAdministratorStart = true,
                StartAsAdministrator = true
            }
        }
    };
}
