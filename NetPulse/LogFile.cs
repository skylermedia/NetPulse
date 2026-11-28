using System.Text;

namespace NetPulse
{
    // Keeps the log on disk as well, one file per day under %AppData%\NetPulse\logs, so what
    // happened during a session can be looked at afterwards. Files older than two weeks are
    // deleted when NetPulse starts.
    internal sealed class LogFile : IDisposable
    {
        private const int KeepDays = 14;

        public static readonly string Folder = Path.Combine(SettingsStore.Folder, "logs");

        private StreamWriter? writer;
        private DateTime writerDate;
        private bool failed;

        public bool Enabled { get; set; }

        public void Write(DateTime time, LogLevel level, string message)
        {
            if (!Enabled || failed)
            {
                return;
            }
            try
            {
                if (writer == null || writerDate != time.Date)
                {
                    writer?.Dispose();
                    Directory.CreateDirectory(Folder);
                    string path = Path.Combine(Folder, $"NetPulse-{time:yyyy-MM-dd}.log");
                    writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false))
                    {
                        AutoFlush = true
                    };
                    writerDate = time.Date;
                }
                writer.WriteLine($"{time:HH:mm:ss.fff}  {level,-6}  {message}");
            }
            catch
            {
                // Losing the file log must never break monitoring; stop trying until restarted.
                failed = true;
            }
        }

        public static void DeleteOldFiles()
        {
            try
            {
                if (!Directory.Exists(Folder))
                {
                    return;
                }
                var cutoff = DateTime.Now.AddDays(-KeepDays);
                foreach (var file in Directory.EnumerateFiles(Folder, "NetPulse-*.log"))
                {
                    if (File.GetLastWriteTime(file) < cutoff)
                    {
                        File.Delete(file);
                    }
                }
            }
            catch
            {
                // Best effort.
            }
        }

        public void Dispose() => writer?.Dispose();
    }
}
