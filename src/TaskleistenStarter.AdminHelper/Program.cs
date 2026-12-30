using TaskleistenStarter.Core;

namespace TaskleistenStarter.AdminHelper;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            var queue = new AdminQueue(ResolveQueueDirectory(args));
            Directory.CreateDirectory(queue.QueueDirectory);
            File.WriteAllText(
                Path.Combine(queue.QueueDirectory, "helper-last-run.txt"),
                DateTime.Now.ToString("s") + Environment.NewLine +
                "user=" + InteractiveUser.CurrentAccount() + Environment.NewLine +
                "elevated=" + AdminHelperControl.IsCurrentProcessElevated() + Environment.NewLine +
                "queue=" + queue.QueueDirectory + Environment.NewLine);
            var store = ConfigStore.CreateDefault();
            queue.ProcessPending(store, (request, _) =>
            {
                if (!AdminHelperControl.IsCurrentProcessElevated())
                {
                    throw new InvalidOperationException(AdminHelperControl.HelperNotElevatedError);
                }

                ProgramStarter.StartAlreadyElevated(request.Path, request.Arguments, request.WorkingDirectory);
            });
            return 0;
        }
        catch (Exception ex)
        {
            try
            {
                var queue = new AdminQueue(ResolveQueueDirectory(args));
                Directory.CreateDirectory(queue.QueueDirectory);
                File.WriteAllText(
                    Path.Combine(queue.QueueDirectory, "helper-last-error.txt"),
                    DateTime.Now.ToString("s") + Environment.NewLine + ex);
            }
            catch (Exception)
            {
            }

            return 1;
        }
    }

    private static string ResolveQueueDirectory(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--queue" && i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                return args[i + 1].Trim().Trim('"');
            }
        }

        return InteractiveUser.QueueDirectoryFor(InteractiveUser.CurrentAccount());
    }
}
