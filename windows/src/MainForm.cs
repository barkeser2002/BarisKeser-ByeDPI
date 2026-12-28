using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ByeDPI.Windows
{
    internal sealed class MainForm : Form
    {
        public const string RepoUrl = "https://github.com/barkeser2002/BarisKeser-ByeDPI";

        private readonly AppSettings settings;
        private readonly Engine engine = new Engine();
        private readonly Doh dns = new Doh();
        private readonly LocalProxy relay;
        private readonly bool startHidden;
        private bool exiting, loading = true, busy, scanning;

        private ConnectButton connectBtn;
        private Label statusLbl, addrLbl, hintLbl;
        private LinkLabel rescanLink;
        private ComboBox presetBox;
        private TextBox argsBox, logBox;
        private NumericUpDown portBox;
        private CheckBox proxyChk, dohChk, bootChk, autoChk, trayChk;
        private NotifyIcon tray;
        private ToolStripMenuItem trayToggle;

        public MainForm(AppSettings settings, bool startHidden, string startupNote)
        {
            this.settings = settings;
            this.startHidden = startHidden;
            relay = new LocalProxy(dns);
            dns.Enabled = settings.UseDoh;

            Text = "ByeDPI";
            Icon = LoadIcon();
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(440, 780);

            BuildUi();
            BuildTray();
            LoadSettingsIntoUi();
            loading = false;

            engine.Output += line => UiLog(line);
            engine.Crashed += code => BeginInvokeSafe(() =>
            {
                relay.Stop();
                RestoreProxy();
                UpdateState();
                ShowError(string.Format(S.EngineStopped, code));
            });

            if (!string.IsNullOrEmpty(startupNote)) Log(startupNote);
            if (!settings.FirstRunDone) { settings.FirstRunDone = true; settings.Save(); }
            UpdateState();
        }

        // ---------------- UI ----------------

        private void BuildUi()
        {
            Controls.Add(new PictureBox
            {
                Image = LoadImage("ByeDPI.wordmark.png"),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(20, 16),
                Size = new Size(124, 44),
                BackColor = Color.Transparent,
            });

            Controls.Add(new Label
            {
                Text = S.StatusLabel,
                ForeColor = Theme.Brass,
                Font = new Font("Segoe UI Semibold", 8f),
                AutoSize = true,
                Location = new Point(22, 74),
            });
            Controls.Add(new Panel { BackColor = Theme.Brass, Location = new Point(170, 82), Size = new Size(250, 1) });

            connectBtn = new ConnectButton { Location = new Point(110, 98), Size = new Size(220, 220), Text = S.Connect, BackColor = Theme.Bg };
            connectBtn.Click += (s, e) => Toggle();
            Controls.Add(connectBtn);

            statusLbl = new Label
            {
                Location = new Point(20, 326),
                Size = new Size(400, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI Semibold", 10.5f),
            };
            Controls.Add(statusLbl);

            addrLbl = new Label
            {
                Location = new Point(20, 350),
                Size = new Size(400, 20),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.Muted,
                Font = new Font("Consolas", 9f),
            };
            Controls.Add(addrLbl);

            var card = new Panel { Location = new Point(16, 382), Size = new Size(408, 278), BackColor = Theme.Surface };
            Controls.Add(card);

            card.Controls.Add(new Label { Text = S.Strategy, Location = new Point(12, 12), AutoSize = true, ForeColor = Theme.Muted });
            rescanLink = new LinkLabel
            {
                Text = S.Rescan,
                Location = new Point(180, 12),
                Size = new Size(112, 18),
                TextAlign = ContentAlignment.TopRight,
                LinkColor = Theme.Brass,
                ActiveLinkColor = Theme.Red,
                VisitedLinkColor = Theme.Brass,
            };
            rescanLink.LinkClicked += async (s, e) => await RescanAsync(force: true);
            card.Controls.Add(rescanLink);

            presetBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(12, 32),
                Size = new Size(280, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Surface2,
                ForeColor = Theme.Text,
            };
            presetBox.Items.Add(S.Auto);
            foreach (var p in Presets.All) presetBox.Items.Add(S.Tr ? p.NameTr : p.NameEn);
            presetBox.Items.Add(S.Custom);
            presetBox.SelectedIndexChanged += (s, e) => OnPresetChanged();
            card.Controls.Add(presetBox);

            card.Controls.Add(new Label { Text = S.Port, Location = new Point(304, 12), AutoSize = true, ForeColor = Theme.Muted });
            portBox = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 65535,
                Location = new Point(304, 32),
                Size = new Size(92, 26),
                BackColor = Theme.Surface2,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
            };
            portBox.ValueChanged += (s, e) => { if (!loading) { settings.Port = (int)portBox.Value; settings.Save(); UpdateState(); } };
            card.Controls.Add(portBox);

            argsBox = new TextBox
            {
                Multiline = true,
                Location = new Point(12, 66),
                Size = new Size(384, 46),
                BackColor = Theme.Surface2,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f),
            };
            argsBox.TextChanged += (s, e) => OnArgsEdited();
            card.Controls.Add(argsBox);

            proxyChk = Check(S.SetProxy, 122, card);
            proxyChk.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                settings.SetSystemProxy = proxyChk.Checked;
                settings.Save();
                if (engine.Running) { if (settings.SetSystemProxy) ApplyProxy(settings.Port); else RestoreProxy(); }
                UpdateState();
            };
            dohChk = Check(S.UseDoh, 150, card);
            dohChk.CheckedChanged += (s, e) => { if (!loading) { settings.UseDoh = dns.Enabled = dohChk.Checked; settings.Save(); } };
            bootChk = Check(S.StartWithWindows, 178, card);
            bootChk.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                try { AppSettings.SetStartWithWindows(bootChk.Checked, null); }
                catch (Exception ex) { ShowError(ex.Message); }
            };
            autoChk = Check(S.AutoConnect, 206, card);
            autoChk.CheckedChanged += (s, e) => { if (!loading) { settings.AutoConnect = autoChk.Checked; settings.Save(); } };
            trayChk = Check(S.CloseToTray, 234, card);
            trayChk.CheckedChanged += (s, e) => { if (!loading) { settings.CloseToTray = trayChk.Checked; settings.Save(); } };

            hintLbl = new Label
            {
                Location = new Point(18, 666),
                Size = new Size(404, 34),
                ForeColor = Theme.Muted,
                Font = new Font("Segoe UI", 8.25f),
            };
            Controls.Add(hintLbl);

            logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.None,
                Location = new Point(16, 702),
                Size = new Size(408, 50),
                BackColor = Theme.Surface,
                ForeColor = Theme.Muted,
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 8f),
            };
            Controls.Add(logBox);

            var footer = new LinkLabel
            {
                Text = "ByeDPI " + Installer.Version + " · GitHub",
                Location = new Point(16, 756),
                Size = new Size(408, 18),
                TextAlign = ContentAlignment.MiddleCenter,
                LinkColor = Theme.Brass,
                ActiveLinkColor = Theme.Red,
                VisitedLinkColor = Theme.Brass,
                Font = new Font("Segoe UI", 8f),
            };
            footer.LinkClicked += (s, e) => { try { Process.Start(RepoUrl); } catch { } };
            Controls.Add(footer);
        }

        private static CheckBox Check(string text, int y, Control parent)
        {
            var c = new CheckBox { Text = text, Location = new Point(12, y), Size = new Size(384, 24), ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat };
            c.FlatAppearance.BorderColor = Theme.Line;
            c.FlatAppearance.CheckedBackColor = Theme.Red;
            parent.Controls.Add(c);
            return c;
        }

        private void BuildTray()
        {
            var menu = new ContextMenuStrip();
            trayToggle = new ToolStripMenuItem(S.Connect, null, (s, e) => Toggle());
            menu.Items.Add(trayToggle);
            menu.Items.Add(new ToolStripMenuItem(S.Show, null, (s, e) => ShowFromTray()));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(S.Exit, null, (s, e) => ExitApp()));
            tray = new NotifyIcon { Icon = Icon, Text = "ByeDPI", ContextMenuStrip = menu, Visible = true };
            tray.DoubleClick += (s, e) => ShowFromTray();
        }

        private static int ToCombo(int preset) =>
            preset == AppSettings.AutoPreset ? 0 : preset == AppSettings.CustomPreset ? Presets.All.Length + 1 : preset + 1;

        private static int FromCombo(int index) =>
            index == 0 ? AppSettings.AutoPreset : index == Presets.All.Length + 1 ? AppSettings.CustomPreset : index - 1;

        private void LoadSettingsIntoUi()
        {
            presetBox.SelectedIndex = ToCombo(settings.Preset);
            argsBox.Text = settings.Args;
            argsBox.ReadOnly = settings.Preset != AppSettings.CustomPreset;
            portBox.Value = settings.Port;
            proxyChk.Checked = settings.SetSystemProxy;
            dohChk.Checked = settings.UseDoh;
            try { bootChk.Checked = AppSettings.StartWithWindows; } catch { }
            autoChk.Checked = settings.AutoConnect;
            trayChk.Checked = settings.CloseToTray;
        }

        private void OnPresetChanged()
        {
            if (loading) return;
            settings.Preset = FromCombo(presetBox.SelectedIndex);
            loading = true;
            argsBox.Text = settings.Args;
            argsBox.ReadOnly = settings.Preset != AppSettings.CustomPreset;
            loading = false;
            settings.Save();
            UpdateState();
            if (settings.Preset == AppSettings.AutoPreset && string.IsNullOrEmpty(settings.AutoArgs) && engine.Running)
                _ = RescanAsync(force: true);
            else RestartIfRunning();
        }

        private void OnArgsEdited()
        {
            if (loading || argsBox.ReadOnly) return;
            settings.CustomArgs = argsBox.Text.Replace("\r", " ").Replace("\n", " ");
            settings.Save();
        }

        // ---------------- Connect / disconnect ----------------

        private void Toggle()
        {
            if (busy) return;
            if (engine.Running) Disconnect();
            else _ = ConnectAsync();
        }

        private async Task ConnectAsync()
        {
            if (busy || engine.Running) return;
            int port = settings.Port;
            if (!Engine.PortFree(port)) { ShowError(string.Format(S.PortBusy, port)); return; }

            busy = true;
            bool scannedNow = false;
            try
            {
                // First connect in automatic mode: find the strategy before connecting.
                if (settings.Preset == AppSettings.AutoPreset && string.IsNullOrEmpty(settings.AutoArgs))
                {
                    await RescanAsync(force: false);
                    scannedNow = true;
                }

                if (!StartEngine(port)) return;
            }
            finally
            {
                busy = false;
                UpdateState();
            }

            // Automatic mode with a saved result: re-check in the background, since the network
            // (and so the best strategy) may have changed since the last scan.
            if (settings.Preset == AppSettings.AutoPreset && !scanning && !scannedNow && engine.Running)
                _ = RescanAsync(force: false, background: true);
        }

        private bool StartEngine(int port)
        {
            int enginePort = Engine.FreePort();
            try
            {
                engine.Start(enginePort, settings.Args);
                relay.Start(port, enginePort);
            }
            catch (Exception ex)
            {
                engine.Stop();
                relay.Stop();
                ShowError(ex.Message);
                return false;
            }
            if (settings.SetSystemProxy) ApplyProxy(port);
            return true;
        }

        private void Disconnect()
        {
            relay.Stop();
            engine.Stop();
            RestoreProxy();
            UpdateState();
        }

        private void RestartIfRunning()
        {
            if (!engine.Running) return;
            relay.Stop();
            engine.Stop();
            StartEngine(settings.Port);
            UpdateState();
        }

        /// <summary>Runs the automatic strategy scan and switches to the best result.</summary>
        private async Task RescanAsync(bool force, bool background = false)
        {
            if (scanning) return;
            scanning = true;
            if (!background) UpdateState();
            try
            {
                Log(S.ScanningLong);
                List<StrategyScore> scores = await AutoStrategy.ScanAsync(dns, l => UiLog(l));
                var best = scores.FirstOrDefault(s => s.Passed > 0);
                if (best == null)
                {
                    Log(S.AutoNone);
                    if (!background) tray.ShowBalloonTip(4000, "ByeDPI", S.AutoNone, ToolTipIcon.Warning);
                    return;
                }

                var current = scores.FirstOrDefault(s => s.Args == settings.AutoArgs);
                bool better = current == null || best.Passed > current.Passed;
                if (force || string.IsNullOrEmpty(settings.AutoArgs) || better)
                {
                    bool changed = settings.AutoArgs != best.Args;
                    settings.AutoArgs = best.Args;
                    settings.AutoName = best.Name;
                    settings.Save();
                    string msg = string.Format(S.AutoFound, best.Name, best.Passed, best.Total);
                    Log(msg);
                    if (settings.Preset == AppSettings.AutoPreset)
                    {
                        loading = true;
                        argsBox.Text = settings.Args;
                        loading = false;
                        if (changed && engine.Running) RestartIfRunning();
                    }
                }
            }
            catch (Exception ex) { Log("! " + ex.Message); }
            finally
            {
                scanning = false;
                UpdateState();
            }
        }

        private void ApplyProxy(int port)
        {
            if (!settings.ProxySaved)
            {
                settings.Saved = SystemProxy.Query();
                settings.ProxySaved = true;
                settings.Save();
            }
            if (!SystemProxy.Apply(port)) Log("! InternetSetOption");
        }

        private void RestoreProxy()
        {
            if (!settings.ProxySaved) return;
            SystemProxy.Restore(settings.Saved);
            settings.ProxySaved = false;
            settings.Save();
        }

        private void UpdateState()
        {
            bool on = engine.Running;
            bool wait = busy || (scanning && !on);
            connectBtn.Connected = on;
            connectBtn.Text = wait ? S.Scanning : on ? S.Disconnect : S.Connect;
            statusLbl.Text = "● " + (wait ? S.ScanningLong : on ? S.Connected : S.Disconnected);
            statusLbl.ForeColor = on ? Theme.Green : wait ? Theme.Brass : Theme.Muted;
            addrLbl.Text = "127.0.0.1:" + settings.Port;
            portBox.Enabled = !on && !busy;
            rescanLink.Visible = settings.Preset == AppSettings.AutoPreset;
            rescanLink.Enabled = !scanning;

            if (!settings.SetSystemProxy) hintLbl.Text = string.Format(S.ProxyOff, settings.Port);
            else if (settings.Preset == AppSettings.AutoPreset)
                hintLbl.Text = string.IsNullOrEmpty(settings.AutoName) ? S.AutoPending : S.Strategy + ": " + settings.AutoName;
            else hintLbl.Text = "";

            trayToggle.Text = on ? S.Disconnect : S.Connect;
            string t = "ByeDPI · " + (on ? S.Connected : S.Disconnected);
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
        }

        // ---------------- Window / tray lifecycle ----------------

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated)
            {
                CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (settings.AutoConnect) BeginInvoke(new Action(() => { _ = ConnectAsync(); }));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && settings.CloseToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                tray.ShowBalloonTip(2500, "ByeDPI", S.StillRunning, ToolTipIcon.Info);
                return;
            }
            Shutdown();
            base.OnFormClosing(e);
        }

        private void Shutdown()
        {
            relay.Stop();
            engine.Stop();
            RestoreProxy();
            tray.Visible = false;
        }

        public void ExitApp()
        {
            exiting = true;
            Close();
        }

        public void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        public void NotifyInstalled() => tray.ShowBalloonTip(3000, "ByeDPI", S.Installed, ToolTipIcon.Info);

        // ---------------- helpers ----------------

        private void UiLog(string line) => BeginInvokeSafe(() => Log(line));

        private void Log(string line)
        {
            if (logBox.TextLength > 20000) logBox.Text = logBox.Text.Substring(10000);
            logBox.AppendText(line + Environment.NewLine);
        }

        private void BeginInvokeSafe(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { }
        }

        private void ShowError(string msg)
        {
            Log("! " + msg);
            if (Visible) MessageBox.Show(this, msg, "ByeDPI · " + S.Error, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else tray.ShowBalloonTip(4000, "ByeDPI", msg, ToolTipIcon.Warning);
        }

        private static Image LoadImage(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return s == null ? null : new Bitmap(Image.FromStream(s));
        }

        private static Icon LoadIcon()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ByeDPI.app.ico"))
                return s == null ? SystemIcons.Application : new Icon(s);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { relay.Stop(); engine.Dispose(); tray?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
