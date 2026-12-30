using System.Text.Json;

namespace TaskleistenStarter.Core;

public sealed class AdminQueue
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public AdminQueue(string queueDirectory)
    {
        QueueDirectory = queueDirectory ?? throw new ArgumentNullException(nameof(queueDirectory));
    }

    public string QueueDirectory { get; }

    public static AdminQueue CreateDefault() => new(AppPaths.DefaultQueueRoot);

    public string RequestPath(string id) => Path.Combine(QueueDirectory, id + ".request.json");
    public string ResultPath(string id) => Path.Combine(QueueDirectory, id + ".result.json");

    public void Enqueue(AdminLaunchRequest request)
    {
        Directory.CreateDirectory(QueueDirectory);
        var path = RequestPath(request.Id);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(request, JsonOptions));
        File.Copy(tmp, path, overwrite: true);
        File.Delete(tmp);
    }

    public IReadOnlyList<AdminLaunchRequest> ReadPendingRequests()
    {
        if (!Directory.Exists(QueueDirectory))
        {
            return Array.Empty<AdminLaunchRequest>();
        }

        var list = new List<AdminLaunchRequest>();
        foreach (var file in Directory.GetFiles(QueueDirectory, "*.request.json"))
        {
            try
            {
                var request = JsonSerializer.Deserialize<AdminLaunchRequest>(File.ReadAllText(file), JsonOptions);
                if (request is not null && !string.IsNullOrWhiteSpace(request.Id))
                {
                    list.Add(request);
                }
            }
            catch (Exception)
            {
                TryDelete(file);
            }
        }

        return list;
    }

    public void WriteResult(AdminLaunchResult result)
    {
        Directory.CreateDirectory(QueueDirectory);
        File.WriteAllText(ResultPath(result.Id), JsonSerializer.Serialize(result, JsonOptions));
    }

    public AdminLaunchResult? TryReadResult(string id)
    {
        var path = ResultPath(id);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AdminLaunchResult>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void Complete(string id)
    {
        TryDelete(RequestPath(id));
        TryDelete(ResultPath(id));
    }

    public int ProcessPending(ConfigStore store, Action<AdminLaunchRequest, ProfileConfig>? onAllowed = null)
    {
        var processed = 0;
        foreach (var request in ReadPendingRequests())
        {
            var result = new AdminLaunchResult { Id = request.Id };
            try
            {
                if (DateTimeOffset.UtcNow - request.RequestedAt > TimeSpan.FromMinutes(2))
                {
                    throw new InvalidOperationException("Die Administrator-Anfrage ist abgelaufen.");
                }

                var config = store.Load(request.ProfileId);
                AdminStartPolicy.EnsureAllowed(config, request);
                onAllowed?.Invoke(request, config);
                result.Ok = true;
            }
            catch (Exception ex)
            {
                result.Ok = false;
                result.Error = ex.Message;
            }

            WriteResult(result);
            TryDelete(RequestPath(request.Id));
            processed++;
        }

        return processed;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
