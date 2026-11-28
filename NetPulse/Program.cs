using System;
using System.Threading;
using System.Windows.Forms;

namespace NetPulse
{
    static class Program
    {
        // Two copies of NetPulse would fight over the same adapter priorities, so only one runs.
        // Starting it again (say, from the Start menu while it sits in the tray) signals the
        // running copy to show its window instead.
        private const string InstanceName = @"Local\NetPulse.SingleInstance";
        private const string ShowEventName = @"Local\NetPulse.Show";

        [STAThread]
        static void Main(string[] args)
        {
            using var instance = new Mutex(true, InstanceName, out bool firstInstance);
            if (!firstInstance)
            {
                try
                {
                    using var show = EventWaitHandle.OpenExisting(ShowEventName);
                    show.Set();
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                    // The other copy is still starting up or shutting down.
                }
                return;
            }
            using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

            // All the app's words, from AppText.txt (built into the app).
            AppText.Load();

            // Each ping waits on a thread-pool thread, and a check can send a few dozen at once
            // (several connections × pings × servers). Having the threads ready up front means
            // none of them waits for the pool to grow.
            ThreadPool.GetMinThreads(out int workers, out int io);
            ThreadPool.SetMinThreads(Math.Max(workers, 32), io);

            // Per-monitor DPI keeps the window and mini strip sharp when moved between screens.
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool startedWithWindows = Array.Exists(args, arg => arg.Equals(Autostart.Argument, StringComparison.OrdinalIgnoreCase));
            using var form = new Form1(startedWithWindows);
            var registration = ThreadPool.RegisterWaitForSingleObject(showEvent, (_, _) =>
            {
                try
                {
                    if (form.IsHandleCreated && !form.IsDisposed)
                    {
                        form.BeginInvoke(new Action(form.ShowFromAnotherInstance));
                    }
                }
                catch (InvalidOperationException)
                {
                    // Closing down.
                }
            }, null, Timeout.Infinite, false);

            Application.Run(form);
            registration.Unregister(null);
        }
    }
}
