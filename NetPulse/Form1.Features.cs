using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // The extras around monitoring: keyboard shortcuts, starting and stopping with games, the
    // settings and stats windows, and the mini strip's click-through.
    public partial class Form1
    {
        // ---------------------------------------------------------------- App options

        // Applies the options that take effect straight away (the rest apply at the next start).
        private void ApplyAppOptions()
        {
            logFile.Enabled = settings.WriteLogFile;
            miniWidget.ApplyOptions(settings.MiniOpacity, settings.MiniShowAllLinks, settings.MiniLocked, settings.MiniClickThrough);
            trayIcon.SetClickThrough(settings.MiniClickThrough);
            UpdateHotkeys();
            gameTimer.Enabled = settings.AutoMonitorGames && settings.GameProcesses.Length > 0;
            if (!gameTimer.Enabled)
            {
                autoStartedFor = null;
                gameSuppressed = false;
            }
        }

        private bool settingsOpen;

        private void SettingsButton_Click(object? sender, EventArgs e) => OpenSettings();

        // The one place every setting is changed. Startup, games, the mini strip, shortcuts and the
        // log apply straight away; the rest is read when monitoring starts, so while it runs those
        // changes wait for a restart (which "Save & restart" does).
        private void OpenSettings(SettingsPage page = SettingsPage.Mode)
        {
            if (settingsOpen || IsDisposed)
            {
                return;
            }
            settingsOpen = true;
            try
            {
                if (!Visible && !inMiniMode)
                {
                    ShowDashboard();
                }
                bool monitoringNow = monitorTask != null;
                using var form = new SettingsForm(settings, monitoringNow, page);
                if (form.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                bool wasVerbose = settings.VerboseLog;
                // Keep what changed elsewhere while the window was open.
                settings = form.Result with
                {
                    AdaptersToRestore = settings.AdaptersToRestore,
                    MiniX = settings.MiniX,
                    MiniY = settings.MiniY
                };
                ApplyAppOptions();
                SaveSettings();
                if (wasVerbose != settings.VerboseLog)
                {
                    Log(settings.VerboseLog ? "Logging every check." : "Logging changes only, plus a summary each minute.");
                }

                if (monitorTask == null)
                {
                    ResetDashboard();
                    Log("Settings saved.");
                }
                else if (form.RestartRequested)
                {
                    StopMonitoring(restart: true);
                }
                else
                {
                    Log("Settings saved. Mode, connections and switching changes apply the next time monitoring starts.");
                }
            }
            finally
            {
                settingsOpen = false;
            }
        }

        private void StatsButton_Click(object? sender, EventArgs e) => ShowStats();

        private void ShowStats()
        {
            if (statsForm == null || statsForm.IsDisposed)
            {
                statsForm = new StatsForm(stats) { StartPosition = FormStartPosition.CenterScreen };
            }
            statsForm.Show();
            if (statsForm.WindowState == FormWindowState.Minimized)
            {
                statsForm.WindowState = FormWindowState.Normal;
            }
            statsForm.Activate();
        }

        private void ToggleClickThrough()
        {
            settings = settings with { MiniClickThrough = !settings.MiniClickThrough };
            ApplyAppOptions();
            SaveSettings();
            Log(settings.MiniClickThrough
                ? "Mini strip click-through on: clicks go to whatever is underneath it. Ctrl+Alt+T or the tray menu turns it off."
                : "Mini strip click-through off.");
        }

        // ---------------------------------------------------------------- Games

        // Every few seconds, checks whether one of the listed games is running. Monitoring starts
        // when one appears and stops when it closes, unless you started monitoring yourself. If you
        // stop it while the game runs, it stays stopped until that game closes.
        private readonly System.Windows.Forms.Timer gameTimer = new() { Interval = 5000 };
        private string? autoStartedFor;
        private bool gameSuppressed;
        private bool checkingGames;

        private async void GameTimer_Tick(object? sender, EventArgs e)
        {
            if (checkingGames || !settings.AutoMonitorGames || settings.GameProcesses.Length == 0)
            {
                return;
            }
            checkingGames = true;
            try
            {
                var wanted = settings.GameProcesses;
                string? running = await Task.Run(() => FindRunningGame(wanted));
                if (IsDisposed)
                {
                    return;
                }

                if (running == null)
                {
                    gameSuppressed = false;
                    if (autoStartedFor is { } game && monitorTask != null)
                    {
                        autoStartedFor = null;
                        Log($"{game} closed, so monitoring stops.");
                        StopMonitoring();
                    }
                    autoStartedFor = null;
                }
                else if (monitorTask == null && !startPending && !gameSuppressed && autoStartedFor == null)
                {
                    autoStartedFor = running;
                    Log($"{running} is running, so monitoring starts.");
                    ToggleMonitoring();
                }
            }
            finally
            {
                checkingGames = false;
            }
        }

        private static string? FindRunningGame(string[] names)
        {
            var wanted = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            string? found = null;
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (found == null && wanted.Contains(process.ProcessName))
                        {
                            found = process.ProcessName;
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // Exited while the list was being read.
                    }
                }
            }
            return found;
        }

        // A stop you asked for while a game had started monitoring keeps it off until the game closes.
        private void OnUserStoppedMonitoring()
        {
            if (autoStartedFor != null)
            {
                autoStartedFor = null;
                gameSuppressed = true;
            }
        }

        // ---------------------------------------------------------------- Keyboard shortcuts

        private enum Hotkey { Mini = 1, StartStop, NextLink, Resume, ClickThrough }

        private static readonly (Hotkey Id, Keys Key, string Name)[] Hotkeys =
        {
            (Hotkey.Mini, Keys.M, "Ctrl+Alt+M"),
            (Hotkey.StartStop, Keys.S, "Ctrl+Alt+S"),
            (Hotkey.NextLink, Keys.N, "Ctrl+Alt+N"),
            (Hotkey.Resume, Keys.A, "Ctrl+Alt+A"),
            (Hotkey.ClickThrough, Keys.T, "Ctrl+Alt+T")
        };

        private readonly HashSet<Hotkey> registeredHotkeys = new();

        private void UpdateHotkeys()
        {
            UnregisterHotkeys();
            if (!settings.HotkeysEnabled || !IsHandleCreated)
            {
                return;
            }
            var taken = new List<string>();
            foreach (var (id, key, name) in Hotkeys)
            {
                if (RegisterHotKey(Handle, (int)id, ModControl | ModAlt | ModNoRepeat, (uint)key))
                {
                    registeredHotkeys.Add(id);
                }
                else
                {
                    taken.Add(name);
                }
            }
            if (taken.Count > 0)
            {
                Log($"Couldn't use {string.Join(", ", taken)}: another app already uses them.", LogLevel.Warn);
            }
        }

        private void UnregisterHotkeys()
        {
            if (IsHandleCreated)
            {
                foreach (var id in registeredHotkeys)
                {
                    UnregisterHotKey(Handle, (int)id);
                }
            }
            registeredHotkeys.Clear();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnregisterHotkeys();
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey)
            {
                OnHotkey((Hotkey)m.WParam.ToInt32());
                return;
            }
            base.WndProc(ref m);
        }

        private void OnHotkey(Hotkey hotkey)
        {
            switch (hotkey)
            {
                case Hotkey.Mini:
                    if (inMiniMode)
                    {
                        ShowDashboard();
                    }
                    else
                    {
                        EnterMiniMode();
                    }
                    break;
                case Hotkey.StartStop:
                    ToggleMonitoring();
                    break;
                case Hotkey.NextLink:
                    if (monitor is { } session)
                    {
                        var links = session.Links;
                        int index = links.ToList().IndexOf(session.Active);
                        RequestManualSwitch(links[(index + 1) % links.Count]);
                    }
                    break;
                case Hotkey.Resume:
                    monitor?.ResumeAutomatic();
                    break;
                case Hotkey.ClickThrough:
                    ToggleClickThrough();
                    break;
            }
        }

        private const int WmHotkey = 0x0312;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModNoRepeat = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
