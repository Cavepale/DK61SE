using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DK61SE
{
    static class SetupProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool remove = args.Contains("--disinstalla"); L.Current = Installer.Language;
            if (args.Contains("--silenzioso"))
                try { if (remove) Installer.Uninstall(args.Contains("--anche-profili")); else Installer.Install(!args.Contains("--senza-desktop"), args.Contains("--avvio-automatico")); return 0; }
                catch (Exception) { return 1; }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (var f = new SetupForm(remove)) Application.Run(f);
            return 0;
        }
    }

    sealed class SetupForm : Form
    {
        static readonly Color Bg = Hex(0x121417), Panel = Hex(0x1B1E22), Raise = Hex(0x262A30), Ink = Hex(0xF0F2F5), Soft = Hex(0xA5AEB9), Acc = Hex(0x4CC2FF), OnAcc = Hex(0x04202F), Edge = Hex(0x737D89), Warn = Hex(0xF1C265);
        static Color Hex(int v) => Color.FromArgb(255, v >> 16, v >> 8 & 255, v & 255);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

        /// <summary>Pulsante piatto con angoli arrotondati, uguale a quelli del programma.</summary>
        sealed class Btn : Button
        {
            public bool Main; bool over;
            public Btn() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; Font = new Font("Segoe UI Semibold", 9.5f); Size = new Size(120, 36); }
            protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor);
                var c = !Enabled ? Raise : Main ? (over ? Hex(0x74D0FF) : Acc) : over ? Hex(0x2F343B) : Raise;
                using (var p = Round(new RectangleF(1, 1, Width - 3, Height - 3), Height / 6f)) { using (var b = new SolidBrush(c)) g.FillPath(b, p); if (Focused && ShowFocusCues) using (var pen = new Pen(Ink, 2)) g.DrawPath(pen, p); }
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, !Enabled ? Edge : Main ? OnAcc : Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
        static GraphicsPath Round(RectangleF r, float d) { d *= 2; var p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }

        readonly bool remove; readonly string old; readonly Label title = new Label(), ver = new Label(), text = new Label(); readonly List<LinkLabel> langs = new List<LinkLabel>(); readonly CheckBox one = new CheckBox(), two = new CheckBox();
        readonly Btn go = new Btn { Main = true }, cancel = new Btn(); readonly LinkLabel link = new LinkLabel(); bool done, busy, kept;

        public SetupForm(bool remove)
        {
            this.remove = remove; old = Installer.Installed; L.Current = Installer.Language;
            Icon = new Icon(typeof(SetupForm).Assembly.GetManifestResourceStream("app.ico"));
            AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; Font = new Font("Segoe UI", 9.75f);
            ClientSize = new Size(520, 350); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Panel; ForeColor = Ink;
            var pic = new PictureBox { Image = new Icon(Icon, 256, 256).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(28, 26, 56, 56) };
            title.SetBounds(100, 26, 392, 32); title.Font = new Font("Segoe UI Semibold", 16f);
            ver.SetBounds(102, 60, 160, 22); ver.ForeColor = Soft; text.SetBounds(28, 104, 464, 72); text.ForeColor = Soft;
            foreach (var c in new[] { one, two }) { c.FlatStyle = FlatStyle.Flat; c.FlatAppearance.BorderColor = Edge; c.FlatAppearance.CheckedBackColor = Panel; c.FlatAppearance.MouseOverBackColor = Panel; c.Cursor = Cursors.Hand; }
            one.SetBounds(28, 184, 464, 28); two.SetBounds(28, 214, 464, 28);
            if (remove) two.Visible = false; else { one.Checked = old == null || Installer.HasAutostart; two.Checked = old == null || Installer.HasDesktopLink; }
            Style(link, "github.com/Cavepale"); link.SetBounds(28, 308, 200, 22); link.LinkClicked += (s, e) => Info.OpenGitHub();
            int x = 292; foreach (var (code, name, width) in new[] { ("en", "English", 62), ("zh", "简体中文", 72), ("it", "Italiano", 62) })
            {
                var l = new LinkLabel { Tag = code, Bounds = new Rectangle(x, 60, width, 22), TextAlign = ContentAlignment.TopRight }; Style(l, name); x += width + 2;
                l.LinkClicked += (s, e) => { if (busy) return; L.Current = code; Texts(); }; langs.Add(l); Controls.Add(l);
            }
            go.Location = new Point(372, 298); cancel.Location = new Point(244, 298);
            go.Click += async (s, e) => await Go(); cancel.Click += (s, e) => Close();
            Controls.AddRange(new Control[] { title, ver, text, one, two, link, cancel, go, pic }); AcceptButton = go; CancelButton = cancel; Texts();
            int dark = 1; DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            FormClosing += (s, e) => e.Cancel = busy;
        }

        static void Style(LinkLabel l, string t) { l.Text = t; l.LinkColor = Acc; l.ActiveLinkColor = Ink; l.LinkBehavior = LinkBehavior.HoverUnderline; }

        /// <summary>Scrive tutti i testi nella lingua scelta, in base al punto in cui si trova l'installazione.</summary>
        void Texts()
        {
            Text = L.T(remove ? "Rimuovi DK61SE" : "Installa DK61SE"); ver.Text = L.T("Versione {0}", Info.Version); cancel.Text = L.T("Annulla");
            foreach (var l in langs) { bool now = (string)l.Tag == L.Current; l.LinkColor = now ? Ink : Acc; l.LinkBehavior = now ? LinkBehavior.NeverUnderline : LinkBehavior.HoverUnderline; }
            if (done)
            {
                title.Text = L.T(remove ? "Rimosso" : "Installato"); go.Text = L.T(remove || !Installer.HasWebView ? "Chiudi" : "Apri DK61SE");
                text.Text = remove ? L.T("DK61SE non è più su questo PC.") + (kept ? "\n" + L.T("Profili e macro sono stati conservati, nel caso lo reinstallassi.") : "")
                    : Installer.HasWebView ? L.T("Collega la tastiera con il cavo USB e premi Apri DK61SE.\n\nSe hai ancora il vecchio programma della tastiera, chiudilo: due insieme si disturbano.\nPer rimuovere DK61SE usa le Impostazioni di Windows, sezione App.")
                    : L.T("Manca WebView2, il componente gratuito di Microsoft che mostra la finestra. Scaricalo dal sito Microsoft, installalo e poi apri DK61SE dal menu Start.");
                return;
            }
            title.Text = remove ? L.T("Rimuovi DK61SE") : "DK61SE"; text.ForeColor = Soft;
            text.Text = remove ? L.T("Il programma verrà tolto da questo PC. La tastiera continua a funzionare normalmente.")
                : (old == null ? L.T("Tasti, Snap Key, macro, luci e profili della tua DK61SE.") : old == Info.Version ? L.T("È già installato: puoi reinstallarlo senza perdere profili e macro.") : L.T("Aggiorna la versione {0}. Profili e macro restano.", old)) + "\n" + L.T("Si installa solo per il tuo utente, senza permessi di amministratore.");
            one.Text = L.T(remove ? "Elimina anche i miei profili e le macro" : "Apri DK61SE all'avvio di Windows"); two.Text = L.T("Crea un collegamento sul desktop");
            go.Text = L.T(remove ? "Rimuovi" : old == null ? "Installa" : old == Info.Version ? "Reinstalla" : "Aggiorna");
        }

        async Task Go()
        {
            if (done) { if (!remove) Open(); Close(); return; }
            bool a = one.Checked, b = two.Checked; busy = true; go.Enabled = cancel.Enabled = one.Enabled = two.Enabled = false; go.Text = L.T("Attendi…");
            string error = null;
            try { await Task.Run(() => { if (remove) Installer.Uninstall(a); else Installer.Install(b, a); }); }
            catch (Exception e) { error = e is IOException || e is UnauthorizedAccessException ? e.Message : L.T("Qualcosa è andato storto: {0}", e.Message); }
            busy = false; go.Enabled = cancel.Enabled = one.Enabled = two.Enabled = true;
            if (error != null) { text.ForeColor = Warn; text.Text = error; go.Text = L.T("Riprova"); return; }
            done = true; kept = !a; one.Visible = two.Visible = cancel.Visible = false; text.Height = link.Top - link.Height - text.Top - 12; text.ForeColor = Ink;
            if (!remove && !Installer.HasWebView)
            {
                text.ForeColor = Warn; var w = new LinkLabel { Bounds = new Rectangle(text.Left, link.Top - link.Height - 8, text.Width, link.Height) };
                Style(w, L.T("Apri la pagina di Microsoft")); w.LinkClicked += (s, e) => Info.Open("https://developer.microsoft.com/microsoft-edge/webview2/"); Controls.Add(w);
            }
            foreach (var l in langs) l.Visible = false;
            Texts(); go.Focus();
        }
        static void Open() { if (Installer.HasWebView) try { Process.Start(Installer.Exe)?.Dispose(); } catch (Exception) { /* si può aprire dal menu Start */ } }
    }
}
