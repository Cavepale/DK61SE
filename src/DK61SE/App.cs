using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DK61SE
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool sim = args.Contains("--simula");
            using (var mutex = new Mutex(true, "DK61SE-programma" + (sim ? "-simula" : ""), out bool first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "DK61SE-mostra" + (sim ? "-simula" : "")))
            {
                if (!first) { show.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var app = new App(sim, args.Contains("--avvio"), show)) Application.Run(app);
            }
        }
    }

    /// <summary>Tastiera finta per provare il programma senza DK61SE: non esiste alcun collegamento USB.</summary>
    sealed class SimulatedUsb : IUsb
    {
        public List<DeviceInfo> Find() => new List<DeviceInfo> { new DeviceInfo { Path = "simulata", Name = "DK61SE", Pid = 1, Feature = 8, Output = 8 } };
        public bool SetFeature(string p, byte[] d) => true;
        public byte[] Ask(string p, byte[] d) => new byte[] { 7, 1, 0, 0, 0, 0, 0, 0 };
        public bool Write(string p, byte[] d) => true;
    }

    static class Autostart
    {
        const string Path = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "DK61SE";
        static string Command => "\"" + Application.ExecutablePath + "\" --avvio";
        public static bool On
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Path)) return string.Equals(k?.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase); }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Path)) if (value) k.SetValue(Name, Command); else k.DeleteValue(Name, false); }
        }
    }

    /// <summary>Coordina tutto. I metodi pubblici si chiamano solo dal thread dell'interfaccia.</summary>
    sealed class App : ApplicationContext
    {
        /// <summary>Finestra invisibile: riceve da Windows l'avviso "qualcosa è stato collegato o scollegato".</summary>
        sealed class Listener : Form
        {
            public event Action DevicesChanged;
            public Listener() { ShowInTaskbar = false; _ = Handle; }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x219) DevicesChanged?.Invoke(); base.WndProc(ref m); }
        }

        public Settings Settings; public readonly bool Sim;
        readonly Engine engine = new Engine(); readonly Hook hook; readonly MacroRunner macros; readonly Board board;
        readonly Listener ui = new Listener(); readonly NotifyIcon tray; MainForm form;
        readonly System.Windows.Forms.Timer save = new System.Windows.Forms.Timer { Interval = 400 }, watch = new System.Windows.Forms.Timer { Interval = 5000 }, usb = new System.Windows.Forms.Timer { Interval = 500 };
        readonly RegisteredWaitHandle showWait, quitWait; readonly EventWaitHandle quit; readonly Icon icon;
        bool rival, scanning, closed;
        volatile List<Macro> macroList;

        public App(bool sim, bool boot, EventWaitHandle show)
        {
            Sim = sim; Settings = Store.Load(); macroList = Settings.data.macros;
            if (sim) Settings.opt.pid = 1;
            icon = new Icon(typeof(App).Assembly.GetManifestResourceStream("app.ico"));
            board = new Board(sim ? (IUsb)new SimulatedUsb() : new HidUsb());
            macros = new MacroRunner(Sender.Send, engine.HeldMods);
            hook = new Hook(engine.OnKey, OnCommand);
            tray = new NotifyIcon { Icon = icon, Text = "DK61SE", Visible = true, ContextMenuStrip = new ContextMenuStrip() };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Show(); };
            tray.ContextMenuStrip.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };
            save.Tick += (s, e) => { save.Stop(); SaveNow(); };
            watch.Tick += (s, e) => Watch();
            usb.Tick += (s, e) => { usb.Stop(); RefreshDevice(); };
            ui.DevicesChanged += () => { usb.Stop(); usb.Start(); };
            SystemEvents.SessionSwitch += OnSession;
            SystemEvents.UserPreferenceChanged += OnPreference;
            showWait = ThreadPool.RegisterWaitForSingleObject(show, (s, t) => Post(Show), null, -1, false);
            quit = new EventWaitHandle(false, EventResetMode.AutoReset, Info.QuitSignal);
            quitWait = ThreadPool.RegisterWaitForSingleObject(quit, (s, t) => Post(ExitThread), null, -1, false);
            engine.Configure(Settings.data);
            Watch(); watch.Start(); RefreshDevice();
            if (!(boot && Settings.opt.tray)) Show();
        }

        void Post(Action a) { if (!closed && ui.IsHandleCreated) try { ui.BeginInvoke(a); } catch (InvalidOperationException) { /* in chiusura */ } }

        // ---- tastiera e protezione giochi

        void RefreshDevice()
        {
            Task.Run(() => { try { return board.Refresh(Settings.opt.pid); } catch (Exception) { return false; } }).ContinueWith(t => Post(() =>
            {
                if (!t.Result) return;
                Update();
                if (board.State == "ready") { ReadVersion(); SendLights(); }
            }));
        }
        void ReadVersion() => Task.Run(() => board.ReadVersion()).ContinueWith(t => Post(PushState));

        /// <summary>Avvisa se è aperto anche il vecchio programma della tastiera. È solo un avviso: qui non si spegne nulla.</summary>
        void Watch()
        {
            if (scanning) return; scanning = true;
            Task.Run(() => { var all = Process.GetProcessesByName("ShinetekTools"); foreach (var p in all) p.Dispose(); return all.Length > 0; }).ContinueWith(t => Post(() =>
            {
                scanning = false; if (t.IsFaulted || t.Result == rival) return;
                rival = t.Result; PushState();
            }));
        }

        /// <summary>Il programma ascolta la tastiera finché la DK61SE è collegata e confermata, qualunque altro programma sia aperto.</summary>
        void Update()
        {
            bool on = board.State == "ready";
            if (on && !hook.Active) { engine.ReleaseAll(); hook.Start(); }
            else if (!on && hook.Active) { macros.StopAndWait(); hook.Stop(); Sender.Send(engine.ReleaseAll()); }
            PushState();
        }

        void SendLights() { var p = Settings.data.profiles[Settings.data.p]; if (p.lit) board.Lights(p.fx, p.b, p.s, ok => { if (!ok) Post(() => form?.Toast(L.T("La tastiera non ha accettato il comando delle luci"))); }); }

        // ---- comandi

        void OnCommand(string c)
        {
            // Le macro partono subito da questo thread; il resto passa dall'interfaccia.
            if (c.StartsWith("macro:")) { var m = macroList.FirstOrDefault(x => x.name == c.Substring(6)); if (m != null) macros.Toggle(m); }
            else if (c.StartsWith("m:")) { var l = macroList; int i = int.Parse(c.Substring(2)); if (i < l.Count && Settings.data.profiles[Settings.data.p].on.macro) macros.Toggle(l[i]); }
            else if (c == "run:Calcolatrice") Start("calc.exe", "");
            else if (c == "run:Questo PC") Start("explorer.exe", "shell:MyComputerFolder");
            else Post(() =>
            {
                var d = Settings.data;
                if (c == "sus") Suspend(!engine.Suspended);
                else if (c == "snap") { var s = d.profiles[d.p].snap; s.on = !s.on; Apply(); PushData(); }
                else if (c == "next") UseProfile((d.p + 1) % d.profiles.Count);
                else if (c.StartsWith("p:")) UseProfile(int.Parse(c.Substring(2)));
            });
        }
        static void Start(string file, string arg) { try { Process.Start(file, arg)?.Dispose(); } catch (Exception) { /* programma assente: niente da avviare */ } }

        public void Suspend(bool v) { engine.Suspended = v; if (v) macros.Stop(); PushState(); }
        public void Pause(bool v) { engine.Paused = v; if (v) macros.Stop(); }
        public void UseProfile(int i) { if (i < 0 || i >= Settings.data.profiles.Count) return; Settings.data.p = i; macros.Stop(); Apply(); PushData(); }

        void Apply() { engine.Configure(Settings.data); macroList = Settings.data.macros; SendLights(); save.Stop(); save.Start(); tray.Text = Short("DK61SE: " + Settings.data.profiles[Settings.data.p].name); }
        static string Short(string s) => s.Length > 60 ? s.Substring(0, 60) : s;

        /// <summary>Dati modificati dall'interfaccia.</summary>
        public void SetData(Data d)
        {
            var before = Store.ToJson(d); Settings.data = Store.Clean(d);
            if (!Settings.data.profiles[Settings.data.p].on.macro) macros.Stop();
            Apply(); if (Store.ToJson(Settings.data) != before) PushData();
        }
        public void SetOptions(Options o)
        {
            o.pid = Settings.opt.pid; Settings.opt = o; Store.Fix(Settings); save.Stop(); save.Start(); form?.Theme();
        }
        public void Confirm() { if (board.State != "found") return; Settings.opt.pid = board.Pid; save.Start(); RefreshDevice(); }
        public void Forget() { if (Sim) return; Settings.opt.pid = 0; save.Start(); RefreshDevice(); }
        public void Factory() { Task.Run(() => board.FactoryLights()).ContinueWith(t => Post(() => form?.Toast(t.Status == TaskStatus.RanToCompletion && t.Result ? L.T("Luci di fabbrica ripristinate") : L.T("La tastiera non ha accettato il ripristino")))); }

        public void Export()
        {
            using (var f = new SaveFileDialog { Filter = L.T("Profili DK61SE") + "|*.dk61se", FileName = L.T("Profili DK61SE"), AddExtension = true })
                if (f.ShowDialog(form) == DialogResult.OK) try { File.WriteAllText(f.FileName, Store.ToJson(Settings.data), new UTF8Encoding(false)); form?.Toast(L.T("Profili e macro salvati")); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { form?.Toast(L.T("Non riesco a scrivere in quella cartella")); }
        }
        public void Import()
        {
            using (var f = new OpenFileDialog { Filter = L.T("Profili DK61SE") + "|*.dk61se" })
            {
                if (f.ShowDialog(form) != DialogResult.OK) return;
                Data d = null;
                try { if (new FileInfo(f.FileName).Length < 16 * 1024 * 1024) d = Store.Parse<Data>(File.ReadAllText(f.FileName, Encoding.UTF8)); } catch (Exception) { /* non è un file valido: avviso sotto */ }
                if (d?.profiles == null || d.profiles.Count == 0) { form?.Toast(L.T("Questo file non contiene profili DK61SE")); return; }
                if (MessageBox.Show(form, L.T("I profili e le macro attuali verranno sostituiti con quelli del file. Continuare?"), L.T("Importa"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                Settings.data = Store.Clean(d); Apply(); PushData(); form?.Toast(L.T("Profili e macro caricati"));
            }
        }

        // ---- aggiornamenti: "" mai controllato, check, none, new, down, open, offline, bad

        string update = ""; Release found; int percent;
        void SetUpdate(string s) { update = s; PushState(); }

        public void CheckUpdate()
        {
            if (update == "check" || update == "down") return;
            found = null; SetUpdate("check");
            Task.Run(() => Updater.Latest()).ContinueWith(t => Post(() =>
            {
                if (t.IsFaulted) { _ = t.Exception; SetUpdate("offline"); return; }
                found = t.Result; var mine = Updater.Normal(typeof(App).Assembly.GetName().Version);
                SetUpdate(found != null && found.Version > mine ? "new" : "none");
            }));
        }

        /// <summary>Scarica, controlla e apre il setup. È il setup a chiedere conferma, chiudere questo programma e sostituirlo.</summary>
        public void InstallUpdate()
        {
            var u = found; if (u == null || (update != "new" && update != "bad" && update != "offline" && update != "open")) return;
            percent = 0; SetUpdate("down");
            Task.Run(() => { var path = Updater.Download(u, p => Post(() => { percent = p; if (p % 5 == 0) PushState(); })); Updater.Run(path, u); }).ContinueWith(t => Post(() =>
            {
                if (!t.IsFaulted) { SetUpdate("open"); return; }
                SetUpdate(t.Exception.GetBaseException() is DamagedException ? "bad" : "offline");
            }));
        }

        // ---- interfaccia

        public object State => new Dictionary<string, object>
        {
            ["dev"] = board.State, ["name"] = board.Name ?? "", ["pid"] = board.Pid.ToString("X4"), ["fw"] = board.Firmware ?? "", ["rival"] = rival,
            ["sus"] = engine.Suspended, ["auto"] = Autostart.On, ["sim"] = Sim, ["hook"] = hook.Active, ["upd"] = update, ["updVer"] = found?.Text ?? "", ["updPct"] = percent, ["ver"] = Info.Version
        };
        public void PushState() => form?.Send("state", State);
        void PushData() => form?.Send("data", Settings.data);

        void Show()
        {
            if (form == null) { form = new MainForm(this, icon); form.FormClosed += (s, e) => { form = null; engine.Paused = false; }; }
            form.Show(); if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal; form.Activate();
        }

        void BuildMenu()
        {
            var m = tray.ContextMenuStrip.Items; m.Clear();
            m.Add(L.T("Apri DK61SE"), null, (s, e) => Show()); m.Add(new ToolStripSeparator());
            var d = Settings.data;
            for (int i = 0; i < d.profiles.Count && i < 30; i++) { int n = i; m.Add(new ToolStripMenuItem(d.profiles[i].name.Replace("&", "&&"), null, (s, e) => UseProfile(n)) { Checked = i == d.p }); }
            m.Add(new ToolStripSeparator()); m.Add(new ToolStripMenuItem(L.T("Sospendi tutto"), null, (s, e) => Suspend(!engine.Suspended)) { Checked = engine.Suspended });
            m.Add(L.T("Esci"), null, (s, e) => ExitThread());
        }

        void OnSession(object s, SessionSwitchEventArgs e) => Post(() => { macros.Stop(); Sender.Send(engine.ReleaseAll()); });
        void OnPreference(object s, UserPreferenceChangedEventArgs e) => Post(() => form?.Theme());
        void SaveNow() { if (Sim) return; try { Store.Save(Settings); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { form?.Toast(L.T("Non riesco a salvare le impostazioni")); } }

        protected override void ExitThreadCore()
        {
            if (!closed)
            {
                closed = true; watch.Stop(); usb.Stop(); if (save.Enabled) { save.Stop(); SaveNow(); }
                SystemEvents.SessionSwitch -= OnSession; SystemEvents.UserPreferenceChanged -= OnPreference; showWait.Unregister(null); quitWait.Unregister(null); quit.Dispose();
                macros.StopAndWait(); hook.Stop(); Sender.Send(engine.ReleaseAll());
                tray.Visible = false; tray.Dispose(); form?.Dispose();
            }
            base.ExitThreadCore();
        }
    }
}
