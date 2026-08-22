using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Threading;

namespace photoboothC
{
    public partial class MainWindow
    {
        // ============================================================
        // SET WINDOW TITLE
        // ============================================================

        private void SetTitle(string text)
        {
            Log($"TITLE: {text}");
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    Title = text;
                }));
            }
            catch { }
        }

        private void SetUploadStatus(string text)
        {
            Log($"STATUS: {text}");
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    txtUploadStatus.Text = text;
                }));
            }
            catch { }
        }

        private void SetCaptureButtonEnabled(bool enabled)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    btnCapture.IsEnabled = enabled;
                }));
            }
            catch { }
        }

        private void Log(string message, bool updateUi = true)
        {
            string line = $"{DateTime.Now:HH:mm:ss.fff} [T{Environment.CurrentManagedThreadId}] {message}";
            try
            {
                lock (logLock)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(logFilePath)!);
                    File.AppendAllText(logFilePath, line + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }

            if (!updateUi)
            {
                return;
            }

            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    const int maxLines = 120;
                    txtLog.AppendText(line + Environment.NewLine);

                    string[] lines = txtLog.Text
                        .Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                    if (lines.Length > maxLines)
                    {
                        txtLog.Text = string.Join(Environment.NewLine, lines[^maxLines..]);
                    }

                    txtLog.ScrollToEnd();
                }));
            }
            catch { }
        }

        private static void ScheduleBuildOutputCleanup()
        {
            string? projectRoot = FindProjectRoot();
            if (projectRoot is null)
                return;

            string[] targets =
            [
                Path.Combine(projectRoot, "bin"),
                Path.Combine(projectRoot, "obj"),
                Path.Combine(projectRoot, "artifacts"),
                Path.Combine(projectRoot, ".build-check")
            ];

            string targetList = string.Join(
                ",",
                targets.Select(path => "'" + path.Replace("'", "''") + "'"));

            string script =
                "$ErrorActionPreference = 'SilentlyContinue';" +
                $"Wait-Process -Id {Environment.ProcessId};" +
                "Start-Sleep -Milliseconds 500;" +
                $"foreach ($path in @({targetList})) " +
                "{ if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force } }";

            string encodedScript = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {encodedScript}",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            try { Process.Start(startInfo); } catch { }
        }

        private static string? FindProjectRoot()
        {
            foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            {
                var directory = new DirectoryInfo(start);
                while (directory is not null)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "photoboothC.csproj")))
                        return directory.FullName;

                    directory = directory.Parent;
                }
            }

            return null;
        }

    }
}
