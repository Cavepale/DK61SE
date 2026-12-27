using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace DK61SE
{
    /// <summary>La finestra. Quando si chiude libera tutta la memoria dell'interfaccia; il programma resta vicino all'orologio.</summary>
    sealed class MainForm : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        readonly App app; readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill }; bool ready;

        public MainForm(App app, Icon icon)
        {
            this.app = app; Icon = icon; Text = app.Sim ? "DK61SE (" + L.T("simulazione") + ")" : "DK61SE";
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(1280, 800); MinimumSize = new Size(900, 640); StartPosition = FormStartPosition.CenterScreen;
            var area = Screen.PrimaryScreen.WorkingArea; if (Width > area.Width || Height > area.Height) WindowState = FormWindowState.Maximized;
            Controls.Add(web); Theme(); Load += async (s, e) => await Init();
        }

        bool Dark
        {
            get
            {
                if (app.Settings.opt.theme != "sys") return app.Settings.opt.theme == "dark";
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
        }
        public void Theme()
        {
            int d = Dark ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref d, 4);
            web.DefaultBackgroundColor = BackColor = Dark ? Color.FromArgb(0x12, 0x14, 0x17) : Color.FromArgb(0xE9, 0xEB, 0xEE);
        }

        async System.Threading.Tasks.Task Init()
        {
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Environment.GetEnvironmentVariable("DK61SE_DATI") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DK61SE"), "Finestra"));
                await web.EnsureCoreWebView2Async(env);
                if (IsDisposed) return;
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(this, L.T("Per mostrare la finestra serve WebView2, il componente gratuito di Microsoft già presente in Windows 11 e nella maggior parte dei PC con Windows 10.\n\nCercalo su microsoft.com come \"WebView2 Runtime\", installalo e riapri il programma."), "DK61SE", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close(); return;
            }
            catch (Exception) when (IsDisposed) { return; }
            var c = web.CoreWebView2; var s = c.Settings;
            s.AreDevToolsEnabled = s.AreDefaultContextMenusEnabled = s.AreBrowserAcceleratorKeysEnabled = s.IsStatusBarEnabled = s.IsZoomControlEnabled = s.IsPasswordAutosaveEnabled = s.IsGeneralAutofillEnabled = s.AreHostObjectsAllowed = false;
            c.NewWindowRequested += (o, e) => e.Handled = true;
            bool loaded = false;
            c.NavigationStarting += (o, e) => { if (loaded) e.Cancel = true; loaded = true; };
            c.WebMessageReceived += (o, e) => { try { Receive(Store.Parse<Dictionary<string, object>>(e.WebMessageAsJson)); } catch (Exception x) when (x is ArgumentException || x is InvalidOperationException || x is KeyNotFoundException || x is InvalidCastException) { Toast(L.T("Questa modifica non è stata salvata")); } };
            using (var r = new StreamReader(typeof(MainForm).Assembly.GetManifestResourceStream("index.html"))) c.NavigateToString(r.ReadToEnd());
        }

        void Receive(Dictionary<string, object> m)
        {
            object v = m.TryGetValue("v", out var x) ? x : null;
            switch ((string)m["t"])
            {
                case "ready": ready = true; Send("init", new Dictionary<string, object> { ["d"] = app.Settings.data, ["o"] = app.Settings.opt, ["s"] = app.State }); break;
                case "data": app.SetData(Store.Convert<Data>(v)); break;
                case "opt": app.SetOptions(Store.Convert<Options>(v)); break;
                case "pause": app.Pause((bool)v); break;
                case "sus": app.Suspend((bool)v); break;
                case "auto": Autostart.On = (bool)v; app.PushState(); break;
                case "confirm": app.Confirm(); break;
                case "forget": app.Forget(); break;
                case "github": Info.OpenGitHub(); break;
                case "check": app.CheckUpdate(); break;
                case "install": app.InstallUpdate(); break;
                case "factory": app.Factory(); break;
                // Le finestre di Windows si aprono dopo aver finito con il messaggio, altrimenti l'interfaccia si bloccherebbe.
                case "export": BeginInvoke((Action)app.Export); break;
                case "import": BeginInvoke((Action)app.Import); break;
            }
        }

        public void Send(string t, object v) { if (ready && !IsDisposed) web.CoreWebView2.PostWebMessageAsJson(Store.ToJson(new Dictionary<string, object> { ["t"] = t, ["v"] = v })); }
        public void Toast(string text) => Send("toast", text);
    }
}
