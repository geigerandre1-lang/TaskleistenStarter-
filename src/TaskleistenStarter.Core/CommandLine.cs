namespace TaskleistenStarter.Core;

public sealed class CommandLine
{
    public string? ProfileId { get; init; }
    public bool InstallAdminHelper { get; init; }
    public bool UninstallAdminHelper { get; init; }
    public bool EnsureSeeds { get; init; }
    public bool CreateShortcuts { get; init; }
    public string? ShortcutDirectory { get; init; }
    public string? ForUser { get; init; }
    public string? QueueDirectory { get; init; }

    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        string? profile = null;
        var install = false;
        var uninstall = false;
        var seeds = false;
        var shortcuts = false;
        string? shortcutDir = null;
        string? forUser = null;
        string? queueDirectory = null;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg is "--profile" or "-p" or "/profile")
            {
                profile = RequireValue(args, ref i, arg);
            }
            else if (arg.StartsWith("--profile=", StringComparison.OrdinalIgnoreCase))
            {
                profile = arg["--profile=".Length..];
            }
            else if (arg is "--install-admin-helper")
            {
                install = true;
            }
            else if (arg is "--uninstall-admin-helper")
            {
                uninstall = true;
            }
            else if (arg is "--ensure-seeds")
            {
                seeds = true;
            }
            else if (arg is "--create-shortcuts")
            {
                shortcuts = true;
            }
            else if (arg is "--shortcut-dir")
            {
                shortcutDir = RequireValue(args, ref i, arg);
            }
            else if (arg is "--for-user")
            {
                forUser = RequireValue(args, ref i, arg);
            }
            else if (arg is "--queue")
            {
                queueDirectory = RequireValue(args, ref i, arg);
            }
        }

        return new CommandLine
        {
            ProfileId = string.IsNullOrWhiteSpace(profile) ? null : AppPaths.SanitizeProfileId(profile),
            InstallAdminHelper = install,
            UninstallAdminHelper = uninstall,
            EnsureSeeds = seeds,
            CreateShortcuts = shortcuts,
            ShortcutDirectory = shortcutDir,
            ForUser = forUser,
            QueueDirectory = queueDirectory
        };
    }

    private static string RequireValue(IReadOnlyList<string> args, ref int index, string name)
    {
        if (index + 1 >= args.Count)
        {
            throw new ArgumentException("Zum Schalter " + name + " fehlt ein Wert.");
        }

        index++;
        return args[index];
    }
}
