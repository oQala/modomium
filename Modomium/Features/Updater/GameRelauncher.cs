using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Modomium.Features.AutoJoin;
using UnityEngine;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Restarts the game after the download: a detached script waits for the current process to end, then starts the
    /// executable again with its original arguments (without <c>-modomium-autojoin</c>: back to the main menu),
    /// inheriting the Steam environment and the current directory. No <c>steam://</c>: on Linux Steam's reaper waits
    /// for all descendants to end and would ignore the restart while the game is "running"; starting the executable
    /// from a descendant keeps a continuous Steam session. On Linux, the inherited environment already holds
    /// <c>LD_PRELOAD</c> and the <c>DOORSTOP_*</c> variables; on Windows the <c>winhttp.dll</c> proxy loads without any
    /// environment. Doorstop marks its process so as not to inject itself into children: <c>DOORSTOP_INITIALIZED</c>
    /// and, on Windows, <c>DOORSTOP_DISABLE</c> must both be removed, otherwise the restarted game has no BepInEx.
    /// The batch is pure ASCII: paths and arguments reach it through environment variables (cmd would decode them with
    /// the console code page, and Wine's cmd ignores <c>chcp</c>), and it is started by its bare name from its folder.
    /// The batch does not test the pid (on a real Windows 11, <c>tasklist | findstr</c> missed the running game): it
    /// loops on the deletion of a lock file the game keeps open without any sharing until it exits, crash included
    /// (Mono opens it with share mode 0 and a handle that is not inherited by the script nor by the restarted game).
    /// Ping by absolute path (external programs may not be found on that PC). Lock missing at the start, still held
    /// after about 7 days, or ping failing: the batch ends without restarting (never a busy loop).
    /// </summary>
    internal static class GameRelauncher
    {
        private const string Var = "MODOMIUM_RELAUNCH_";
        /// <summary>Lock polls, one every ~1 s (ping delay), before giving up: about 7 days.</summary>
        private const int LockPolls = 7 * 24 * 3600;
        /// <summary>Never closed: the lock lives as long as the process (a static outlives a hot reload).</summary>
        private static readonly List<FileStream> s_locks = new List<FileStream>();

        /// <summary>Writes and starts the restart script; true if it runs (the game may then quit).</summary>
        public static bool Start()
        {
            try
            {
                bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
                string[] args = System.Environment.GetCommandLineArgs();
                int pid = Process.GetCurrentProcess().Id;
                string script = Path.Combine(UpdateChecker.PluginFolder, windows ? "relaunch.bat" : "relaunch.sh");
                string lockFile = windows ? Path.Combine(UpdateChecker.PluginFolder, $"relaunch-{pid}-{System.DateTime.UtcNow.Ticks % 100000000}.lock") : null;
                if (lockFile != null)
                    s_locks.Add(new FileStream(lockFile, FileMode.Create, FileAccess.ReadWrite, FileShare.None));
                File.WriteAllText(script, windows ? BatchScript() : ShellScript(pid, args));
                Process.Start(windows ? BatchStart(script, args, lockFile) : Hidden("/bin/sh", ShellQuote(script)));
                Plugin.Log.LogInfo($"Updater: restart script started ({script}), waiting for process {pid} to end");
                return true;
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"Updater: cannot restart the game: {e.Message}");
                return false;
            }
        }

        private static ProcessStartInfo Hidden(string program, string arguments)
        {
            return new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = System.Environment.CurrentDirectory,
            };
        }

        private static ProcessStartInfo BatchStart(string script, string[] args, string lockFile)
        {
            ProcessStartInfo info = Hidden("cmd.exe", "/d /c " + Path.GetFileName(script));
            info.EnvironmentVariables[Var + "CWD"] = info.WorkingDirectory;
            info.EnvironmentVariables[Var + "LOCK"] = lockFile;
            info.WorkingDirectory = Path.GetDirectoryName(script);
            var line = new StringBuilder();
            foreach (string arg in Relaunched(args))
                line.Append(line.Length > 0 ? " " : "").Append(BatchQuote(arg));
            info.EnvironmentVariables[Var + "LINE"] = line.ToString();
            return info;
        }

        private static string ShellScript(int pid, string[] args)
        {
            var sb = new StringBuilder("#!/bin/sh\n");
            sb.Append($"while kill -0 {pid} 2>/dev/null; do sleep 1; done\n");
            sb.Append("unset DOORSTOP_INITIALIZED DOORSTOP_DISABLE\n");
            sb.Append("exec");
            foreach (string arg in Relaunched(args))
                sb.Append(' ').Append(ShellQuote(arg));
            return sb.Append('\n').ToString();
        }

        /// <summary>The last line is expanded as a whole before it runs: the game starts without our variables. Quoted
        /// <c>set</c> only: in <c>set X= &amp; …</c> the value would be the space before the ampersand. No test on the
        /// start: real cmd leaves ERRORLEVEL as the last <c>set</c> of an undefined variable put it.</summary>
        private static string BatchScript()
        {
            string lockFile = $"\"%{Var}LOCK%\"";
            var sb = new StringBuilder("@echo off\r\n");
            sb.Append($"if not exist {lockFile} exit /b 0\r\nset /a POLLS=0\r\n:wait\r\n");
            sb.Append($"del /f /q {lockFile} >nul 2>&1\r\nif not exist {lockFile} goto restart\r\n");
            sb.Append($"set /a POLLS+=1\r\nif %POLLS% geq {LockPolls} exit /b 0\r\n");
            sb.Append("\"%SystemRoot%\\System32\\ping.exe\" -n 2 127.0.0.1 >nul 2>&1 || exit /b 0\r\ngoto wait\r\n");
            sb.Append($":restart\r\ncd /d \"%{Var}CWD%\"\r\n");
            sb.Append("set \"DOORSTOP_INITIALIZED=\" & set \"DOORSTOP_DISABLE=\" & set \"POLLS=\" & ");
            sb.Append($"set \"{Var}CWD=\" & set \"{Var}LINE=\" & set \"{Var}LOCK=\" & start \"\" %{Var}LINE%\r\n");
            return sb.ToString();
        }

        /// <summary>Double quotes; trailing backslashes doubled so that they do not escape the closing one.</summary>
        private static string BatchQuote(string value)
        {
            string text = value.Replace("\"", "");
            return "\"" + text + new string('\\', text.Length - text.TrimEnd('\\').Length) + "\"";
        }

        /// <summary>Executable (absolute path: a bare name would be searched in the PATH) then original arguments,
        /// without the AutoJoin flag.</summary>
        private static System.Collections.Generic.IEnumerable<string> Relaunched(string[] args)
        {
            yield return Path.GetFullPath(args[0]);
            for (int i = 1; i < args.Length; i++)
                if (args[i] != AutoJoinConfig.CommandLineFlag)
                    yield return args[i];
        }

        /// <summary>POSIX single quotes: nothing inside is interpreted.</summary>
        private static string ShellQuote(string value)
        {
            return "'" + value.Replace("'", "'\\''") + "'";
        }
    }
}
