using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ByeDPI.Windows
{
    internal sealed class MainForm : Form
    {
        public const string RepoUrl = "https://github.com/barkeser2002/BarisKeser-ByeDPI";

        private readonly AppSettings settings;
        private readonly Engine engine = new Engine();
        private readonly bool startHidden;
        private bool exiting;
        private bool loading = true;

        private ConnectButton connectBtn;
        private Label statusLbl, addrLbl, hintLbl;
        private ComboBox presetBox;
        private TextBox argsBox, logBox;
        private NumericUpDown portBox;
        private CheckBox proxyChk, bootChk, autoChk, trayChk;
        private NotifyIcon tray;
        private ToolStripMenuItem trayToggle;

        public MainForm(AppSettings settings, bool startHidden, string startupNote)
        {
            this.settings = settings;
            this.startHidden = startHidden;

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
            ClientSize = new Size(440, 760);

            BuildUi();
            BuildTray();
            LoadSettingsIntoUi();
            loading = false;

            engine.Output += line => UiLog(line);
            engine.Crashed += code => BeginInvokeSafe(() =>
            {
                RestoreProxy();
                UpdateState();
                ShowError(string.Format(S.EngineStopped, code));
            });

            if (!string.IsNullOrEmpty(startupNote)) Log(startupNote);
            UpdateState();
        }

        // ---------------- UI ----------------

        private void BuildUi()
        {
            var wordmark = new PictureBox
            {
                Image = LoadImage("ByeDPI.wordmark.png"),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(20, 16),
                Size = new Size(124, 44),
                BackColor = Color.Transparent,
            };
            Controls.Add(wordmark);

            var status = new Label
            {
                Text = S.StatusLabel,
                ForeColor = Theme.Brass,
                Font = new Font("Segoe UI Semibold", 8f),
                AutoSize = true,
                Location = new Point(22, 74),
            };
            Controls.Add(status);
            Controls.Add(new Panel { BackColor = Theme.Brass, Location = new Point(160, 82), Size = new Size(258, 1) });

            connectBtn = new ConnectButton
            {
                Location = new Point(110, 98),
                Size = new Size(220, 220),
                Text = S.Connect,
                BackColor = Theme.Bg,
            };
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

            // Settings card
            var card = new Panel
            {
                Location = new Point(16, 384),
                Size = new Size(408, 250),
                BackColor = Theme.Surface,
            };
            Controls.Add(card);

            card.Controls.Add(new Label { Text = S.Strategy, Location = new Point(12, 12), AutoSize = true, ForeColor = Theme.Muted });
            presetBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(12, 32),
                Size = new Size(280, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Surface2,
                ForeColor = Theme.Text,
            };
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
            proxyChk.CheckedChanged += (s, e) => { if (!loading) { settings.SetSystemProxy = proxyChk.Checked; settings.Save(); ApplyProxyChoiceLive(); UpdateState(); } };
            bootChk = Check(S.StartWithWindows, 150, card);
            bootChk.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                try { AppSettings.StartWithWindows = bootChk.Checked; }
                catch (Exception ex) { ShowError(ex.Message); }
            };
            autoChk = Check(S.AutoConnect, 178, card);
            autoChk.CheckedChanged += (s, e) => { if (!loading) { settings.AutoConnect = autoChk.Checked; settings.Save(); } };
            trayChk = Check(S.CloseToTray, 206, card);
            trayChk.CheckedChanged += (s, e) => { if (!loading) { settings.CloseToTray = trayChk.Checked; settings.Save(); } };

            hintLbl = new Label
            {
                Location = new Point(18, 640),
                Size = new Size(404, 34),
                ForeColor = Theme.Muted,
                Font = new Font("Segoe UI", 8.25f),
            };
            Controls.Add(hintLbl);

            logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(16, 678),
                Size = new Size(408, 52),
                BackColor = Theme.Surface,
                ForeColor = Theme.Muted,
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 8f),
            };
            Controls.Add(logBox);

            var footer = new LinkLabel
            {
                Text = "ByeDPI " + Version() + " · GitHub",
                Location = new Point(16, 736),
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
            var c = new CheckBox
            {
                Text = text,
                Location = new Point(12, y),
                Size = new Size(384, 24),
                ForeColor = Theme.Text,
                FlatStyle = FlatStyle.Flat,
            };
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

        private void LoadSettingsIntoUi()
        {
            presetBox.SelectedIndex = settings.Preset < 0 ? Presets.All.Length : settings.Preset;
            argsBox.Text = settings.Args;
            argsBox.ReadOnly = settings.Preset >= 0;
            portBox.Value = settings.Port;
            proxyChk.Checked = settings.SetSystemProxy;
            try { bootChk.Checked = AppSettings.StartWithWindows; } catch { }
            autoChk.Checked = settings.AutoConnect;
            trayChk.Checked = settings.CloseToTray;
        }

        private void OnPresetChanged()
        {
            if (loading) return;
            int i = presetBox.SelectedIndex;
            bool custom = i >= Presets.All.Length;
            loading = true;
            if (custom)
            {
                settings.Preset = -1;
                argsBox.Text = settings.CustomArgs;
            }
            else
            {
                settings.Preset = i;
                argsBox.Text = Presets.All[i].Args;
            }
            argsBox.ReadOnly = !custom;
            loading = false;
            settings.Save();
            RestartIfRunning();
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
            if (engine.Running) Disconnect();
            else Connect();
        }

        private void Connect()
        {
            if (engine.Running) return;
            if (!File.Exists(Engine.ExePath)) { ShowError(S.MissingEngine); return; }
            int port = settings.Port;
            if (!Engine.PortFree(port)) { ShowError(string.Format(S.PortBusy, port)); return; }
            try
            {
                engine.Start(port, settings.Args);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                return;
            }
            if (settings.SetSystemProxy) ApplyProxy(port);
            UpdateState();
        }

        private void Disconnect()
        {
            engine.Stop();
            RestoreProxy();
            UpdateState();
        }

        private void RestartIfRunning()
        {
            if (!engine.Running) return;
            engine.Stop();
            Connect();
        }

        private void ApplyProxyChoiceLive()
        {
            if (!engine.Running) return;
            if (settings.SetSystemProxy) ApplyProxy(settings.Port);
            else RestoreProxy();
        }

        private void ApplyProxy(int port)
        {
            if (!settings.ProxySaved)
            {
                settings.Saved = SystemProxy.Query();
                settings.ProxySaved = true;
            }
            settings.SavedPort = port;
            settings.Save();
            if (!SystemProxy.Apply(port)) Log("InternetSetOption failed");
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
            connectBtn.Connected = on;
            connectBtn.Text = on ? S.Disconnect : S.Connect;
            statusLbl.Text = "● " + (on ? S.Connected : S.Disconnected);
            statusLbl.ForeColor = on ? Theme.Green : Theme.Muted;
            addrLbl.Text = "127.0.0.1:" + settings.Port;
            portBox.Enabled = !on;
            hintLbl.Text = settings.SetSystemProxy ? S.DnsHint : string.Format(S.ProxyOff, settings.Port);
            trayToggle.Text = on ? S.Disconnect : S.Connect;
            tray.Text = "ByeDPI · " + (on ? S.Connected : S.Disconnected);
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
            if (settings.AutoConnect) BeginInvoke(new Action(Connect));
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
            engine.Stop();
            RestoreProxy();
            tray.Visible = false;
        }

        private void ExitApp()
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

        private static string Version()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v.Major + "." + v.Minor + "." + v.Build;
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
            if (disposing) { engine.Dispose(); tray?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
