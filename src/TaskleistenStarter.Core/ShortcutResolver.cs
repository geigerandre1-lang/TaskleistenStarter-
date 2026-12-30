using System.Runtime.InteropServices;
using System.Text;

namespace TaskleistenStarter.Core;

public static class ShortcutResolver
{
    public static LaunchTarget Resolve(string path, string? arguments = null, string? workingDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Es wurde kein Programmpfad angegeben.");
        }

        var expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        var full = Path.GetFullPath(expanded);
        var args = arguments ?? "";
        var work = workingDirectory ?? "";

        if (full.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            if (!File.Exists(full))
            {
                throw new FileNotFoundException("Die Verknüpfung wurde nicht gefunden.", full);
            }

            var link = ReadShortcut(full);
            if (string.IsNullOrWhiteSpace(link.TargetPath))
            {
                throw new InvalidOperationException("Die Verknüpfung enthält kein Ziel: " + full);
            }

            var combinedArgs = CombineArguments(link.Arguments, args);
            var targetWork = string.IsNullOrWhiteSpace(work) ? link.WorkingDirectory : work;
            return Resolve(link.TargetPath, combinedArgs, targetWork) with { OriginalPath = full };
        }

        if (string.IsNullOrWhiteSpace(work))
        {
            work = Path.GetDirectoryName(full) ?? "";
        }
        else
        {
            work = Environment.ExpandEnvironmentVariables(work);
        }

        return new LaunchTarget
        {
            FileName = full,
            Arguments = args,
            WorkingDirectory = work,
            OriginalPath = full
        };
    }

    public static string CombineArguments(string? first, string? second)
    {
        var a = (first ?? "").Trim();
        var b = (second ?? "").Trim();
        if (a.Length == 0)
        {
            return b;
        }

        if (b.Length == 0)
        {
            return a;
        }

        return a + " " + b;
    }

    private static ShortcutInfo ReadShortcut(string lnkPath)
    {
        var link = (IShellLinkW)new ShellLink();
        var file = (IPersistFile)link;
        file.Load(lnkPath, 0);

        var target = new StringBuilder(260);
        var data = new WIN32_FIND_DATAW();
        link.GetPath(target, target.Capacity, ref data, 0);

        var args = new StringBuilder(1024);
        link.GetArguments(args, args.Capacity);

        var work = new StringBuilder(260);
        link.GetWorkingDirectory(work, work.Capacity);

        return new ShortcutInfo(target.ToString(), args.ToString(), work.ToString());
    }

    private sealed record ShortcutInfo(string TargetPath, string Arguments, string WorkingDirectory);

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, ref WIN32_FIND_DATAW pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WIN32_FIND_DATAW
    {
        public uint dwFileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftCreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftLastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftLastWriteTime;
        public uint nFileSizeHigh;
        public uint nFileSizeLow;
        public uint dwReserved0;
        public uint dwReserved1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string cFileName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
        public string cAlternateFileName;
    }
}
