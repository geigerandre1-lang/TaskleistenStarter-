using System.Drawing;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskleistenStarter.Core;

namespace TaskleistenStarter;

internal static class IconLoader
{
    public static ImageSource Load(string? iconPath, string? programPath, int size = 32)
    {
        try
        {
            var fromIcon = TryLoadPath(iconPath, size);
            if (fromIcon is not null)
            {
                return fromIcon;
            }

            if (!string.IsNullOrWhiteSpace(programPath))
            {
                var resolved = programPath;
                try
                {
                    resolved = ShortcutResolver.Resolve(programPath).FileName;
                }
                catch (Exception)
                {
                    resolved = Environment.ExpandEnvironmentVariables(programPath);
                }

                var extracted = Extract(resolved);
                if (extracted is not null)
                {
                    return extracted;
                }
            }
        }
        catch (Exception)
        {
        }

        return LoadFallback(size);
    }

    public static ImageSource LoadProfileIcon(ProfileConfig config)
    {
        var fromConfig = TryLoadPath(config.IconPath, 32);
        if (fromConfig is not null)
        {
            return fromConfig;
        }

        var seedIcon = FindSeedIcon(config.ProfileId);
        var fromSeed = TryLoadPath(seedIcon, 32);
        return fromSeed ?? LoadFallback(32);
    }

    public static string? FindSeedIcon(string profileId)
    {
        var id = AppPaths.SanitizeProfileId(profileId);
        var names = id.StartsWith("octoplant-", StringComparison.OrdinalIgnoreCase)
            ? new[] { id + ".ico" }
            : id switch
            {
                "tia-portal" => new[] { "tia-portal.ico" },
                "service" => new[] { "service.ico" },
                _ => new[] { "app.ico" }
            };

        foreach (var name in names)
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "SeedIcons", name),
                Path.Combine(AppContext.BaseDirectory, name),
                Path.Combine(AppPaths.ProfileDirectory(AppPaths.DefaultRoot, id), "profile.ico"),
                Path.Combine(AppPaths.ProfileDirectory(AppPaths.DefaultRoot, id), name)
            };
            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static ImageSource LoadFallback(int size)
    {
        foreach (var candidate in new[]
                 {
                     Path.Combine(AppContext.BaseDirectory, "SeedIcons", "app.ico"),
                     Path.Combine(AppContext.BaseDirectory, "app.ico"),
                     Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico")
                 })
        {
            var loaded = TryLoadPath(candidate, size);
            if (loaded is not null)
            {
                return loaded;
            }
        }

        try
        {
            var packed = new BitmapImage(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
            packed.Freeze();
            return packed;
        }
        catch (Exception)
        {
            var fallback = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, new byte[size * size * 4], size * 4);
            fallback.Freeze();
            return fallback;
        }
    }

    private static ImageSource? TryLoadPath(string? path, int size)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(path);
            if (!File.Exists(expanded))
            {
                return null;
            }

            if (expanded.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ||
                expanded.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                expanded.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) ||
                expanded.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
            {
                return LoadBitmap(expanded, size);
            }

            return Extract(expanded);
        }
        catch (Exception)
        {
            return Extract(Environment.ExpandEnvironmentVariables(path));
        }
    }

    private static ImageSource LoadBitmap(string path, int size)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.DecodePixelWidth = size;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static ImageSource? Extract(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using var icon = Icon.ExtractAssociatedIcon(path);
        if (icon is null)
        {
            return null;
        }

        var source = Imaging.CreateBitmapSourceFromHIcon(
            icon.Handle,
            Int32Rect.Empty,
            BitmapSizeOptions.FromWidthAndHeight(32, 32));
        source.Freeze();
        return source;
    }
}
