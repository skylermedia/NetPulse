using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace NetPulse
{
    // "Start NetPulse when I sign in". NetPulse needs admin rights, and the usual Run registry key
    // can't start an elevated app without a UAC prompt, so this uses a scheduled task that runs at
    // sign-in with the highest privileges instead. The task is written as XML so it can also turn
    // off Task Scheduler's defaults that would stop NetPulse: the 3-day time limit and the
    // battery rules.
    internal static class Autostart
    {
        private const string TaskName = "NetPulse";
        public const string Argument = "--autostart";

        public static bool IsEnabled() => RunSchtasks("/Query", "/TN", TaskName).ExitCode == 0;

        // Returns null on success, otherwise what went wrong.
        public static string? Enable()
        {
            string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Can't tell where NetPulse.exe is.");
            string user = WindowsIdentity.GetCurrent().Name;
            string xml = $"""
                <?xml version="1.0" encoding="UTF-16"?>
                <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                  <RegistrationInfo>
                    <Description>Starts NetPulse when you sign in to Windows.</Description>
                  </RegistrationInfo>
                  <Triggers>
                    <LogonTrigger>
                      <Enabled>true</Enabled>
                      <UserId>{SecurityElement.Escape(user)}</UserId>
                      <Delay>PT5S</Delay>
                    </LogonTrigger>
                  </Triggers>
                  <Principals>
                    <Principal id="Author">
                      <UserId>{SecurityElement.Escape(user)}</UserId>
                      <LogonType>InteractiveToken</LogonType>
                      <RunLevel>HighestAvailable</RunLevel>
                    </Principal>
                  </Principals>
                  <Settings>
                    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                    <AllowHardTerminate>true</AllowHardTerminate>
                    <StartWhenAvailable>false</StartWhenAvailable>
                    <Priority>7</Priority>
                  </Settings>
                  <Actions Context="Author">
                    <Exec>
                      <Command>{SecurityElement.Escape(exe)}</Command>
                      <Arguments>{Argument}</Arguments>
                    </Exec>
                  </Actions>
                </Task>
                """;

            string path = Path.Combine(Path.GetTempPath(), $"NetPulse-task-{Guid.NewGuid():N}.xml");
            try
            {
                File.WriteAllText(path, xml, Encoding.Unicode);
                var (exitCode, output) = RunSchtasks("/Create", "/TN", TaskName, "/XML", path, "/F");
                return exitCode == 0 ? null : FirstLine(output, exitCode);
            }
            finally
            {
                try { File.Delete(path); } catch { /* temp file */ }
            }
        }

        public static string? Disable()
        {
            if (!IsEnabled())
            {
                return null;
            }
            var (exitCode, output) = RunSchtasks("/Delete", "/TN", TaskName, "/F");
            return exitCode == 0 ? null : FirstLine(output, exitCode);
        }

        private static string FirstLine(string output, int exitCode) =>
            output.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0) ?? $"schtasks exit code {exitCode}";

        private static (int ExitCode, string Output) RunSchtasks(params string[] arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo("schtasks.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                foreach (var argument in arguments)
                {
                    startInfo.ArgumentList.Add(argument);
                }
                using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Couldn't start schtasks.");
                var stdout = process.StandardOutput.ReadToEndAsync();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit(10_000);
                return (process.HasExited ? process.ExitCode : -1, (error + "\n" + stdout.Result).Trim());
            }
            catch (Exception ex)
            {
                return (-1, ex.Message);
            }
        }
    }
}
