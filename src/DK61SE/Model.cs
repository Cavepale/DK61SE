using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DK61SE
{
    // I nomi in minuscolo sono quelli del file JSON condiviso con l'interfaccia.
    public class Pair { public string a, b; public bool on = true; }
    public class Snap { public bool on; public string mode = "last"; public List<Pair> pairs = new List<Pair>(); }
    public class Switches { public bool map = true, macro = true; }
    public class Profile
    {
        public string name = "", key = "";
        public Dictionary<string, string[]> map = new Dictionary<string, string[]>();
        /// <summary>lit resta false finché non si sceglie un effetto: fino ad allora le luci della tastiera non si toccano.</summary>
        public bool lit;
        public int fx, b = 4, s = 1;
        public Switches on = new Switches();
        public Snap snap = new Snap();
    }
    public class Macro { public string name = "", key = ""; public int rep = 1; public List<object[]> steps = new List<object[]>(); }
    public class Data
    {
        public int p;
        public Dictionary<string, string> keys = new Dictionary<string, string>();
        public List<Profile> profiles = new List<Profile>();
        public List<Macro> macros = new List<Macro>();
    }
    public class Options
    {
        public string theme = "dark";
        /// <summary>en, zh o it. Vuota nelle impostazioni nate prima della 1.2, che erano solo in italiano.</summary>
        public string lang;
        public bool tray = true;
        /// <summary>PID USB confermato dall'utente; 0 = nessuna conferma, quindi non si invia nulla.</summary>
        public int pid;
    }
    public class Settings { public int version = 1; public Data data; public Options opt; }

    public static class Store
    {
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        public static string ToJson(object o) => Json.Serialize(o);
        public static T Parse<T>(string s) => Json.Deserialize<T>(s);
        public static T Convert<T>(object o) => Json.ConvertToType<T>(o);

        public static Data NewData()
        {
            var d = new Data { keys = { ["sus"] = "Ctrl + Alt + 0", ["snap"] = "Ctrl + Alt + S", ["next"] = "Ctrl + Alt + P" } };
            for (int i = 1; i <= 4; i++)
                d.profiles.Add(new Profile { name = L.T("Profilo") + " " + i, key = "Ctrl + Alt + " + i, snap = { pairs = { new Pair { a = "2-1", b = "2-3" }, new Pair { a = "1-2", b = "2-2" } } } });
            return d;
        }

        /// <summary>Ripulisce dati letti da file: valori fuori scala, tasti inesistenti, riferimenti a macro mancanti.</summary>
        public static Data Clean(Data d)
        {
            if (d == null) return NewData();
            string Text(string s, int max) { s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); return s.Length > max ? s.Substring(0, max) : s; }
            int Range(int v, int lo, int hi) => Math.Max(lo, Math.Min(hi, v));
            void Unique<T>(IEnumerable<T> list, Func<T, string> get, Action<T, string> set, string basis)
            {
                var seen = new HashSet<string>();
                foreach (var x in list) { var n = Text(get(x), 32); if (n == "") n = basis; var t = n; for (int i = 2; !seen.Add(t); i++) t = n + " " + i; set(x, t); }
            }
            d.keys = d.keys ?? new Dictionary<string, string>();
            foreach (var k in new[] { "sus", "snap", "next" }) d.keys[k] = d.keys.TryGetValue(k, out var v) ? Text(v, 60) : "";
            d.macros = (d.macros ?? new List<Macro>()).Where(m => m != null).Take(500).ToList();
            foreach (var m in d.macros)
            {
                m.key = Text(m.key, 60); m.rep = Range(m.rep, 1, 999);
                m.steps = (m.steps ?? new List<object[]>()).Select(CleanStep).Where(s => s != null).Take(5000).ToList();
            }
            Unique(d.macros, m => m.name, (m, n) => m.name = n, L.T("Macro"));
            var names = new HashSet<string>(d.macros.Select(m => m.name));

            d.profiles = (d.profiles ?? new List<Profile>()).Where(p => p != null).Take(1000).ToList();
            if (d.profiles.Count == 0) d.profiles = NewData().profiles;
            foreach (var p in d.profiles)
            {
                p.key = Text(p.key, 60); p.fx = Range(p.fx, 0, Protocol.Effects - 1); p.b = Range(p.b, 0, 5); p.s = Range(p.s, 0, 2);
                p.on = p.on ?? new Switches(); p.snap = p.snap ?? new Snap();
                if (p.snap.mode != "first" && p.snap.mode != "none") p.snap.mode = "last";
                p.map = (p.map ?? new Dictionary<string, string[]>()).Where(e => Keys.Position.ContainsKey(e.Key) && ValidAction(e.Value, names)).ToDictionary(e => e.Key, e => e.Value);
                var used = new HashSet<string>();
                p.snap.pairs = (p.snap.pairs ?? new List<Pair>()).Where(q => q?.a != null && q.b != null && q.a != q.b && Keys.Position.ContainsKey(q.a) && Keys.Position.ContainsKey(q.b)
                    && !used.Contains(q.a) && !used.Contains(q.b) && used.Add(q.a) && used.Add(q.b)).ToList();
            }
            Unique(d.profiles, p => p.name, (p, n) => p.name = n, L.T("Profilo"));
            d.p = Range(d.p, 0, d.profiles.Count - 1);
            return d;
        }

        static object[] CleanStep(object[] s)
        {
            if (s == null || s.Length < 2 || s[1] == null) return null;
            var kind = s[0] as string;
            if (kind == "w") { try { return new object[] { "w", Math.Max(0, Math.Min(10000, System.Convert.ToInt32(s[1]))) }; } catch { return null; } }
            return (kind == "d" || kind == "u") && s[1] is string n && Keys.Code.ContainsKey(n) ? new object[] { kind, n } : null;
        }

        static bool ValidAction(string[] a, HashSet<string> macros)
        {
            if (a == null || a.Length != 2 || a[1] == null) return false;
            switch (a[0])
            {
                case "key": return Keys.Code.ContainsKey(a[1]);
                case "combo": return Combo(a[1]) != null;
                case "media": return Keys.Media.ContainsKey(a[1]);
                case "macro": return macros.Contains(a[1]);
                case "off": return true;
                default: return false;
            }
        }

        /// <summary>"Ctrl + Shift + C" verso i tasti da premere, nell'ordine; null se non è valida.</summary>
        public static string[] Combo(string s)
        {
            var parts = (s ?? "").Split(new[] { " + " }, StringSplitOptions.None);
            return parts.Length > 1 && parts.All(Keys.Code.ContainsKey) && parts.Take(parts.Length - 1).All(Keys.IsMod) ? parts : null;
        }

        public static string Folder => Environment.GetEnvironmentVariable("DK61SE_DATI") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DK61SE");
        static string FilePath => Path.Combine(Folder, "impostazioni.json");

        public static Settings Load()
        {
            foreach (var f in new[] { FilePath, FilePath + ".bak" })
                try { if (File.Exists(f)) { var s = Parse<Settings>(File.ReadAllText(f, Encoding.UTF8)); if (s?.data != null || s?.opt != null) { s.opt = s.opt ?? new Options(); if (s.opt.lang == null) s.opt.lang = "it"; return Fix(s); } } } catch (Exception) { /* file rovinato: si prova la copia precedente */ }
            return Fix(new Settings());
        }

        public static Settings Fix(Settings s)
        {
            s.opt = s.opt ?? new Options(); if (!L.Known(s.opt.lang)) s.opt.lang = L.Default;
            L.Current = s.opt.lang; s.data = Clean(s.data);
            if (s.opt.theme != "light" && s.opt.theme != "sys") s.opt.theme = "dark";
            return s;
        }

        public static void Save(Settings s)
        {
            Directory.CreateDirectory(Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, ToJson(s), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak"); else File.Move(tmp, FilePath);
        }
    }
}
