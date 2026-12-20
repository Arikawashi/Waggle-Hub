// Waggle Hub launcher: "Waggle Hub.exe".
// Opens Waggle Hub from the folder this exe is in, with no console window, so it opens like a normal app: it starts
// the hub program, app\WaggleHub.Hub.exe (C# and WPF). Arguments (for example -AutoStart) are passed on. If the hub cannot be started, the reason is shown and
// written to automation\launcher.log.
//
// Build (uses the C# compiler that ships with Windows, nothing to install):
//   launcher\build.ps1
//
// Waggle Hub is free software under the GNU General Public License v3.0 (see LICENSE).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Waggle Hub")]
[assembly: AssemblyProduct("Waggle Hub")]
[assembly: AssemblyDescription("Waggle Hub launcher")]
[assembly: AssemblyVersion("0.5.0.0")]
[assembly: AssemblyFileVersion("0.5.0.0")]

static class WaggleHubLauncher
{
    [STAThread]
    static int Main(string[] args)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        var rest = new List<string>();
        foreach (string a in args)   // -Classic (the old PowerShell hub, now removed) is ignored if an old shortcut still passes it
            if (!string.Equals(a, "-Classic", StringComparison.OrdinalIgnoreCase) && !string.Equals(a, "--classic", StringComparison.OrdinalIgnoreCase)) rest.Add(a);

        string hub = Path.Combine(dir, @"app\WaggleHub.Hub.exe");
        if (!File.Exists(hub))
        {
            Fail(dir, "app\\WaggleHub.Hub.exe was not found next to Waggle Hub.exe.\n\nKeep Waggle Hub.exe in the Waggle Hub folder, with its app folder.");
            return 1;
        }
        return Start(dir, hub, Join(rest), "the Waggle Hub program (app\\WaggleHub.Hub.exe)");
    }

    static int Start(string dir, string exe, string arguments, string what)
    {
        try
        {
            Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir });
            return 0;
        }
        catch (Exception e)
        {
            Fail(dir, "Waggle Hub could not start " + what + ":\n\n" + e.Message);
            return 1;
        }
    }

    static string Join(List<string> args)
    {
        var sb = new StringBuilder();
        foreach (string a in args) sb.Append(' ').Append(Quote(a));
        return sb.ToString();
    }

    static string Quote(string a)
    {
        if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
            return a;
        return "\"" + a.Replace("\"", "\\\"") + "\"";
    }

    static void Fail(string dir, string message)
    {
        try
        {
            string logDir = Path.Combine(dir, "automation");
            if (Directory.Exists(logDir))
                File.AppendAllText(Path.Combine(logDir, "launcher.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  FATAL (launcher): " + message.Replace("\n", " ") + Environment.NewLine);
        }
        catch { }
        MessageBox.Show(message, "Waggle Hub", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
