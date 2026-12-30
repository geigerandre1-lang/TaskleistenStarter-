using TaskleistenStarter.Core;

namespace TaskleistenStarter.AdminHelper;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        try
        {
            var queue = AdminQueue.CreateDefault();
            var store = ConfigStore.CreateDefault();
            queue.ProcessPending(store, (request, _) =>
            {
                ProgramStarter.StartAlreadyElevated(request.Path, request.Arguments, request.WorkingDirectory);
            });
            return 0;
        }
        catch (Exception)
        {
            return 1;
        }
    }
}
