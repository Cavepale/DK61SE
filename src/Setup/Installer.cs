using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DK61SE
{
    /// <summary>
    /// Installazione per il solo utente corrente: niente permessi di amministratore, niente servizi, niente driver.
    /// Tocca soltanto la cartella del programma, i collegamenti e le voci di registro elencate qui sotto.
    /// </summary>
    static class Installer
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DK61SE";
        const string Uninstaller = "Disinstalla.exe", Prefix = "file/";
        static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public static string Folder => Path.Combine(Local, "Programs", "DK61SE");
        public static string Exe => Path.Combine(Folder, "DK61SE.exe");
        static string StartLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "DK61SE.lnk");
        static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "DK61SE.lnk");
        static string UserData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DK61SE");
        static string AutoCommand => "\"" + Exe + "\" --avvio";
        static IEnumerable<string> Files => Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith(Prefix)).Select(n => n.Substring(Prefix.Length));

        public static string Installed { get { using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey)) return File.Exists(Exe) ? k?.GetValue("DisplayVersion") as string : null; } }
        public static bool HasDesktopLink => File.Exists(DesktopLink);
        public static bool HasAutostart { get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("DK61SE") != null; } }

        public static bool HasWebView
        {
            get
            {
                const string id = @"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
                foreach (var (root, path) in new[] { (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\" + id), (Registry.LocalMachine, @"SOFTWARE\" + id), (Registry.CurrentUser, @"Software\" + id) })
                    using (var k = root.OpenSubKey(path)) if (k?.GetValue("pv") is string v && v != "" && v != "0.0.0.0") return true;
                return false;
            }
        }

        /// <summary>File delle versioni precedenti che non servono più.</summary>
        static void Obsolete() { if (Directory.Exists(Folder)) File.Delete(Path.Combine(Folder, "LEGGIMI.txt")); }

        static string SettingsFile => Path.Combine(UserData, "impostazioni.json");
        /// <summary>La lingua già scelta nel programma; italiano se c'è una versione senza lingue; altrimenti inglese.</summary>
        public static string Language
        {
            get
            {
                try { if (File.Exists(SettingsFile)) { var m = Regex.Match(File.ReadAllText(SettingsFile), "\"lang\":\"(en|zh|it)\""); return m.Success ? m.Groups[1].Value : "it"; } } catch (IOException) { /* si usa il valore predefinito */ }
                return L.Default;
            }
        }
        /// <summary>Passa al programma la lingua scelta nel setup, lasciando intatto tutto il resto delle impostazioni.</summary>
        static void SaveLanguage()
        {
            if (File.Exists(SettingsFile) && Language == L.Current) return;
            var json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024, RecursionLimit = 100 };
            Dictionary<string, object> all = null;
            if (File.Exists(SettingsFile)) try { all = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(SettingsFile)); } catch (ArgumentException) { return; }
            all = all ?? new Dictionary<string, object> { ["version"] = 1 };
            var opt = all.TryGetValue("opt", out var o) ? o as Dictionary<string, object> : null; if (opt == null) all["opt"] = opt = new Dictionary<string, object>();
            opt["lang"] = L.Current;
            Directory.CreateDirectory(UserData); var tmp = SettingsFile + ".tmp"; File.WriteAllText(tmp, json.Serialize(all));
            if (File.Exists(SettingsFile)) File.Replace(tmp, SettingsFile, SettingsFile + ".bak"); else File.Move(tmp, SettingsFile);
        }

        public static void Install(bool desktop, bool autostart)
        {
            CloseProgram(); SaveLanguage();
            Directory.CreateDirectory(Folder);
            // Prima si scrive tutto accanto, poi si sostituisce: se il disco è pieno la versione vecchia resta intera.
            foreach (var f in Files)
                using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + f)) using (var to = File.Create(Path.Combine(Folder, f + ".nuovo"))) from.CopyTo(to);
            foreach (var f in Files)
            {
                var target = Path.Combine(Folder, f);
                if (File.Exists(target)) File.Delete(target);
                File.Move(target + ".nuovo", target);
            }
            var self = Assembly.GetExecutingAssembly().Location; var un = Path.Combine(Folder, Uninstaller);
            if (!string.Equals(self, un, StringComparison.OrdinalIgnoreCase)) File.Copy(self, un, true);

            Obsolete();
            Link(StartLink);
            if (desktop) Link(DesktopLink); else File.Delete(DesktopLink);
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (autostart) k.SetValue("DK61SE", AutoCommand); else k.DeleteValue("DK61SE", false);
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "DK61SE"); k.SetValue("DisplayVersion", Info.Version); k.SetValue("DisplayIcon", Exe); k.SetValue("Publisher", "Cavepale");
                k.SetValue("URLInfoAbout", Info.GitHub); k.SetValue("InstallLocation", Folder);
                k.SetValue("UninstallString", "\"" + un + "\" --disinstalla"); k.SetValue("QuietUninstallString", "\"" + un + "\" --disinstalla --silenzioso");
                k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", (int)(new DirectoryInfo(Folder).GetFiles().Sum(f => f.Length) / 1024));
            }
        }

        public static void Uninstall(bool alsoProfiles)
        {
            CloseProgram();
            File.Delete(StartLink); File.Delete(DesktopLink);
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue("DK61SE", false);
            Obsolete();
            // Solo i file installati: se qualcuno ha messo altro nella cartella, resta dov'è.
            if (Directory.Exists(Folder)) foreach (var f in Files) File.Delete(Path.Combine(Folder, f));
            var un = Path.Combine(Folder, Uninstaller);
            if (File.Exists(un))
            {
                // Un programma in esecuzione non può cancellare se stesso, ma può essere spostato tra i file temporanei.
                if (string.Equals(Assembly.GetExecutingAssembly().Location, un, StringComparison.OrdinalIgnoreCase)) File.Move(un, Path.Combine(Path.GetTempPath(), "DK61SE-rimosso-" + Guid.NewGuid().ToString("N") + ".tmp"));
                else File.Delete(un);
            }
            if (Directory.Exists(Folder) && !Directory.EnumerateFileSystemEntries(Folder).Any()) { Directory.SetCurrentDirectory(Path.GetTempPath()); Directory.Delete(Folder); }
            DeleteTree(Path.Combine(Local, "DK61SE", "Finestra"));
            var cache = Path.Combine(Local, "DK61SE"); if (Directory.Exists(cache) && !Directory.EnumerateFileSystemEntries(cache).Any()) Directory.Delete(cache);
            if (alsoProfiles)
            {
                foreach (var f in new[] { "impostazioni.json", "impostazioni.json.bak", "impostazioni.json.tmp" }) { var p = Path.Combine(UserData, f); if (File.Exists(p)) File.Delete(p); }
                if (Directory.Exists(UserData) && !Directory.EnumerateFileSystemEntries(UserData).Any()) Directory.Delete(UserData);
            }
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }

        /// <summary>La memoria della finestra può restare occupata un attimo dopo la chiusura del programma.</summary>
        static void DeleteTree(string path)
        {
            for (int i = 0; Directory.Exists(path) && i < 20; i++) try { Directory.Delete(path, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Thread.Sleep(150); }
        }

        /// <summary>Chiede al programma di chiudersi da solo, così rilascia la tastiera e salva. Non lo termina mai di forza.</summary>
        static void CloseProgram()
        {
            bool Running() { var all = Process.GetProcessesByName("DK61SE"); foreach (var p in all) p.Dispose(); return all.Length > 0; }
            for (int i = 0; i < 40 && Running(); i++)
            {
                if (i % 10 == 0 && EventWaitHandle.TryOpenExisting(Info.QuitSignal, out var h)) using (h) h.Set();
                Thread.Sleep(200);
            }
            if (Running()) throw new IOException(L.T("DK61SE è ancora aperto. Chiudilo dall'icona vicino all'orologio (tasto destro, Esci) e riprova."));
        }

        static void Link(string path)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try { dynamic l = shell.CreateShortcut(path); l.TargetPath = Exe; l.WorkingDirectory = Folder; l.Description = L.T("Configura la tastiera DK61SE"); l.Save(); Marshal.FinalReleaseComObject(l); }
            finally { Marshal.FinalReleaseComObject(shell); }
        }
    }
}
