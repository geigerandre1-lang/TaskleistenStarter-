namespace TaskleistenStarter;

internal sealed class InstanceActivator : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread _thread;

    public InstanceActivator(string profileId, Action onShow)
    {
        var id = profileId.Replace('\\', '_');
        _mutex = new Mutex(true, @"Local\TaskleistenStarter.Mutex." + id, out var created);
        IsPrimary = created;
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\TaskleistenStarter.Show." + id);
        _thread = new Thread(() => Listen(onShow))
        {
            IsBackground = true,
            Name = "TaskleistenStarter.ShowWait"
        };
        if (IsPrimary)
        {
            _thread.Start();
        }
    }

    public bool IsPrimary { get; }

    public void SignalExisting()
    {
        _showEvent.Set();
    }

    private void Listen(Action onShow)
    {
        while (!_cts.IsCancellationRequested)
        {
            if (_showEvent.WaitOne(500))
            {
                try
                {
                    System.Windows.Application.Current?.Dispatcher.Invoke(onShow);
                }
                catch (Exception)
                {
                }
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _showEvent.Set(); } catch (Exception) { }
        _showEvent.Dispose();
        if (IsPrimary)
        {
            try { _mutex.ReleaseMutex(); } catch (Exception) { }
        }

        _mutex.Dispose();
        _cts.Dispose();
    }
}
