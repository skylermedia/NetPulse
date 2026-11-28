using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // The extras around monitoring: keyboard shortcuts, starting and stopping with games, server
    // presets, the options and stats windows, and the mini strip's click-through.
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

        private void OptionsButton_Click(object? sender, EventArgs e)
        {
            using var form = new OptionsForm(settings, monitorTask != null);
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                bool wasVerbose = settings.VerboseLog;
                settings = form.Result;
                ApplyAppOptions();
                SaveSettings();
                if (wasVerbose != settings.VerboseLog)
                {
                    Log(settings.VerboseLog ? "Logging every check." : "Logging changes only, plus a summary each minute.");
                }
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

        // ---------------------------------------------------------------- Server presets

        private void PresetsButton_Click(object? sender, EventArgs e)
        {
            foreach (var old in presetsMenu.Items.Cast<ToolStripItem>().ToList())
            {
                old.Dispose();
            }
            presetsMenu.Items.Clear();

            var presets = settings.Presets();
            string current = serverTextBox.Text.Trim();
            foreach (var preset in presets)
            {
                var item = new ToolStripMenuItem($"{preset.Name}   ·   {preset.Address}", null, (_, _) =>
                {
                    serverTextBox.Text = preset.Address;
                    ResetDashboard();
                })
                {
                    ForeColor = Theme.Text,
                    Font = preset.Address.Equals(current, StringComparison.OrdinalIgnoreCase) ? Theme.Bold : Theme.Body
                };
                presetsMenu.Items.Add(item);
            }

            presetsMenu.Items.Add(new ToolStripSeparator());
            presetsMenu.Items.Add(new ToolStripMenuItem("Save the current server as a preset…", null, (_, _) => AddPreset())
            {
                ForeColor = Theme.Text,
                Enabled = current.Length > 0
            });
            var removeItem = new ToolStripMenuItem("Remove a preset") { ForeColor = Theme.Text, Enabled = presets.Length > 0 };
            foreach (var preset in presets)
            {
                removeItem.DropDownItems.Add(new ToolStripMenuItem(preset.Name, null, (_, _) =>
                    SetPresets(settings.Presets().Where(p => p != preset).ToArray())) { ForeColor = Theme.Text });
            }
            Theme.StyleMenu(removeItem.DropDown);
            presetsMenu.Items.Add(removeItem);
            presetsMenu.Items.Add(new ToolStripMenuItem("Restore the default presets", null, (_, _) => SetPresets(null))
            {
                ForeColor = Theme.Text,
                Enabled = settings.ServerPresets != null
            });

            presetsMenu.Show(presetsButton, new Point(0, presetsButton.Height));
        }

        private void AddPreset()
        {
            string server = serverTextBox.Text.Trim();
            if (InputDialog.Ask(this, "Save preset", $"A name for {server}:") is { } name)
            {
                SetPresets(settings.Presets().Where(p => !p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    .Append(new ServerPreset(name, server)).ToArray());
            }
        }

        private void SetPresets(ServerPreset[]? presets)
        {
            settings = settings with { ServerPresets = presets };
            SaveSettings();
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
