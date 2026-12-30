using System.Runtime.InteropServices;
using System.Security.Principal;

namespace TaskleistenStarter.Core;

public static class InteractiveUser
{
    private const int WtsUserName = 5;
    private const int WtsDomainName = 7;

    public static string CurrentAccount()
    {
        var session = TryGetSessionAccount();
        if (!string.IsNullOrWhiteSpace(session))
        {
            return session;
        }

        return Environment.UserDomainName + "\\" + Environment.UserName;
    }

    public static string ResolveForSetup(string? requested)
    {
        var session = TryGetSessionAccount();
        var current = WindowsIdentity.GetCurrent().Name;

        if (!string.IsNullOrWhiteSpace(requested))
        {
            var trimmed = requested.Trim();
            if (!string.IsNullOrWhiteSpace(session)
                && !SameAccount(trimmed, session)
                && SameAccount(trimmed, current)
                && AdminHelperControl.IsCurrentProcessElevated())
            {
                return session;
            }

            return trimmed;
        }

        if (!string.IsNullOrWhiteSpace(session))
        {
            return session;
        }

        if (AdminHelperControl.IsCurrentProcessElevated())
        {
            throw new InvalidOperationException(
                "Das angemeldete Benutzerkonto konnte nicht ermittelt werden. Die Aufgabe wurde nicht für das Administratorkonto der UAC-Abfrage eingetragen.");
        }

        return current;
    }

    public static bool SameAccount(string left, string right)
    {
        if (string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            var leftSid = ((SecurityIdentifier)new NTAccount(left).Translate(typeof(SecurityIdentifier))).Value;
            var rightSid = ((SecurityIdentifier)new NTAccount(right).Translate(typeof(SecurityIdentifier))).Value;
            return string.Equals(leftSid, rightSid, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string QueueDirectoryFor(string account)
    {
        var localAppData = TryGetLocalAppData(account)
                           ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, AppPaths.ProductFolderName, "admin-queue");
    }

    public static string? TryGetLocalAppData(string account)
    {
        try
        {
            var sid = ((SecurityIdentifier)new NTAccount(account).Translate(typeof(SecurityIdentifier))).Value;
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + sid);
            var profile = key?.GetValue("ProfileImagePath") as string;
            if (string.IsNullOrWhiteSpace(profile))
            {
                return null;
            }

            return Path.Combine(Environment.ExpandEnvironmentVariables(profile), "AppData", "Local");
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static string? TryGetSessionAccount()
    {
        try
        {
            if (!ProcessIdToSessionId((uint)Environment.ProcessId, out var sessionId))
            {
                sessionId = WTSGetActiveConsoleSessionId();
            }

            if (sessionId == 0xFFFFFFFF)
            {
                return null;
            }

            var user = QuerySessionValue(sessionId, WtsUserName);
            if (string.IsNullOrWhiteSpace(user))
            {
                return null;
            }

            var domain = QuerySessionValue(sessionId, WtsDomainName);
            if (string.IsNullOrWhiteSpace(domain))
            {
                domain = Environment.MachineName;
            }

            return domain + "\\" + user;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? QuerySessionValue(uint sessionId, int infoClass)
    {
        if (!WTSQuerySessionInformation(IntPtr.Zero, sessionId, infoClass, out var buffer, out _) || buffer == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(buffer);
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern uint WTSGetActiveConsoleSessionId();

    [DllImport("kernel32.dll")]
    private static extern bool ProcessIdToSessionId(uint dwProcessId, out uint pSessionId);

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool WTSQuerySessionInformation(
        IntPtr hServer,
        uint sessionId,
        int wtsInfoClass,
        out IntPtr ppBuffer,
        out uint pBytesReturned);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);
}
