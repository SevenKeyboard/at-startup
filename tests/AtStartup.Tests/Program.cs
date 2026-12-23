using System;
using System.Linq;
using Microsoft.Win32;
using SevenKeyboard;

// Uses a temporary HKCU key as the root; the real startup list is never written.
internal static class Program
{
    private const string Name = "Sample";
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private static int Main()
    {
        string rootPath = @"Software\SevenKeyboard.AtStartup.Tests." + Guid.NewGuid().ToString("N");
        try
        {
            using RegistryKey root = Registry.CurrentUser.CreateSubKey(rootPath);
            Check(!AtStartup.HKCU.IsDisabledByWindows(root, Name), "No keys");
            using RegistryKey run = root.CreateSubKey(RunPath);
            using RegistryKey approved = root.CreateSubKey(ApprovedPath);
            approved.SetValue(Name, State(3));
            Check(!AtStartup.HKCU.IsDisabledByWindows(root, Name), "A flag without a registration is not a disabled registration");

            run.SetValue(Name, "\"C:\\sample.exe\"");
            foreach (byte disabled in new byte[] { 1, 3, 7 })
            {
                approved.SetValue(Name, State(disabled));
                Check(AtStartup.HKCU.IsDisabledByWindows(root, Name), $"State {disabled} is disabled");
                Check(((byte[])approved.GetValue(Name)!).SequenceEqual(State(disabled)), "The query changed the flag");
            }
            foreach (byte enabled in new byte[] { 0, 2, 6 })
            {
                approved.SetValue(Name, State(enabled));
                Check(!AtStartup.HKCU.IsDisabledByWindows(root, Name), $"State {enabled} is enabled");
            }

            approved.SetValue(Name, Array.Empty<byte>());
            Check(!AtStartup.HKCU.IsDisabledByWindows(root, Name), "Empty flag");
            approved.SetValue(Name, "text");
            Check(!AtStartup.HKCU.IsDisabledByWindows(root, Name), "Flag of another type");
            approved.DeleteValue(Name);
            Check(!AtStartup.HKCU.IsDisabledByWindows(root, Name), "Missing flag");
            Throws(() => AtStartup.HKCU.IsDisabledByWindows(""));
            Throws(() => AtStartup.HKCU.IsRegistered("a\0b"));
            Throws(() => AtStartup.HKCU.Unregister(""));
            Throws(() => AtStartup.HKCU.Register("a\0b"));
            Console.WriteLine("PASS disabled-by-Windows query and value-name checks");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(rootPath, throwOnMissingSubKey: false);
        }
    }

    // Twelve bytes as Windows writes them: the state, then the time it was switched off.
    private static byte[] State(byte first)
    {
        byte[] state = new byte[12];
        state[0] = first;
        return state;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void Throws(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Expected ArgumentException.");
    }
}
