using System.Collections.Generic;
using System.Linq;

namespace DK61SE
{
    public class Result
    {
        /// <summary>true: il tasto originale non arriva a Windows.</summary>
        public bool Swallow;
        public List<Stroke> Send = new List<Stroke>();
        /// <summary>"sus", "snap", "next", "p:2", "m:0" (scorciatoie), "macro:nome", "run:nome".</summary>
        public string Command;
        /// <summary>La scorciatoia usa Alt o Win: serve un tasto neutro, altrimenti Windows aprirebbe un menu al rilascio.</summary>
        public bool MaskMenu;
    }

    /// <summary>
    /// Decide cosa succede a ogni tasto. Non conosce Windows: riceve scancode e restituisce cosa inviare.
    /// Regola di fondo: il rilascio segue sempre ciò che è stato deciso alla pressione, così nessun tasto resta incastrato
    /// anche se nel frattempo cambiano profilo o impostazioni.
    /// </summary>
    public class Engine
    {
        class Held
        {
            public int Key; public Stroke[] Out; public bool Mapped, Down, Dead; public long Order; public SnapPair Pair;
        }
        class SnapPair { public int A, B; public string Mode; }

        readonly object gate = new object();
        readonly Dictionary<int, Held> held = new Dictionary<int, Held>();
        Dictionary<int, string[]> map = new Dictionary<int, string[]>();
        Dictionary<int, SnapPair> pairs = new Dictionary<int, SnapPair>();
        Dictionary<string, string> shortcuts = new Dictionary<string, string>();
        bool altGr, fakeCtrlSwallowed; long order;

        /// <summary>Tutto sospeso: resta attiva solo la scorciatoia per riattivare.</summary>
        public bool Suspended { get; set; }
        /// <summary>L'interfaccia sta leggendo i tasti (registrazione): passa tutto intatto.</summary>
        public bool Paused { get; set; }

        public void Configure(Data d)
        {
            var p = d.profiles[d.p];
            var m = p.map.Where(e => e.Value[0] == "macro" ? p.on.macro : p.on.map).ToDictionary(e => Keys.Position[e.Key], e => e.Value);
            var q = new Dictionary<int, SnapPair>();
            if (p.snap.on)
                foreach (var x in p.snap.pairs.Where(x => x.on))
                {
                    int a = Keys.Position[x.a], b = Keys.Position[x.b];
                    // Una coppia ha senso solo se i due tasti producono un tasto da tenere premuto.
                    if (new[] { a, b }.Any(k => m.TryGetValue(k, out var v) && v[0] != "key")) continue;
                    q[a] = q[b] = new SnapPair { A = a, B = b, Mode = p.snap.mode };
                }
            var s = new Dictionary<string, string>();
            void Add(string combo, string cmd) { if (!string.IsNullOrEmpty(combo) && !s.ContainsKey(combo)) s[combo] = cmd; }
            foreach (var k in new[] { "sus", "snap", "next" }) Add(d.keys[k], k);
            for (int i = 0; i < d.macros.Count; i++) Add(d.macros[i].key, "m:" + i);
            for (int i = 0; i < d.profiles.Count; i++) Add(d.profiles[i].key, "p:" + i);
            lock (gate) { map = m; pairs = q; shortcuts = s; }
        }

        /// <summary>Ctrl fittizio che Windows genera insieme ad AltGr sulle tastiere italiane.</summary>
        public const int FakeCtrl = 0x21D;

        public static int Normalize(int scan, bool ext) => scan == FakeCtrl ? FakeCtrl : (scan & 0xFF) == 0x36 ? 0x36 : (scan & 0xFF) | (ext ? 0x100 : 0);

        public Result OnKey(int key, bool down)
        {
            lock (gate)
            {
                if (key == FakeCtrl)
                {
                    altGr = down;
                    if (down) fakeCtrlSwallowed = !Paused && !Suspended && map.ContainsKey(0x138);
                    return new Result { Swallow = fakeCtrlSwallowed };
                }
                if (held.TryGetValue(key, out var h)) { if (down) return Repeat(h); held.Remove(key); return Release(h); }
                return down ? Press(key) : new Result();
            }
        }

        Result Press(int key)
        {
            var name = Keys.NameOf(key);
            var h = new Held { Key = key, Order = ++order, Out = new[] { Stroke.Key(key) }, Down = true };
            if (!Paused && name != null && !Keys.IsMod(name))
            {
                var combo = ComboOf(name);
                if (combo != null && shortcuts.TryGetValue(combo, out var cmd) && (!Suspended || cmd == "sus"))
                {
                    h.Down = false; h.Dead = true; held[key] = h;
                    return new Result { Swallow = true, Command = cmd, MaskMenu = combo.Contains("Alt") || combo.Contains("Win") };
                }
            }
            held[key] = h;
            if (Paused || Suspended) return new Result();

            string command = null;
            if (map.TryGetValue(key, out var a))
            {
                h.Mapped = true;
                switch (a[0])
                {
                    case "key": h.Out = new[] { Stroke.Key(Keys.Code[a[1]]) }; break;
                    case "combo": h.Out = Store.Combo(a[1]).Select(n => Stroke.Key(Keys.Code[n])).ToArray(); break;
                    case "media" when Keys.Media[a[1]] != 0: h.Out = new[] { Stroke.Virtual(Keys.Media[a[1]]) }; break;
                    default:
                        h.Down = false; h.Dead = true;
                        if (a[0] == "macro") command = "macro:" + a[1]; else if (a[0] == "media") command = "run:" + a[1];
                        return new Result { Swallow = true, Command = command };
                }
            }

            if (pairs.TryGetValue(key, out var pair))
            {
                h.Pair = pair;
                if (held.TryGetValue(key == pair.A ? pair.B : pair.A, out var other) && other.Pair != null)
                {
                    var r = new Result { Swallow = true };
                    bool wins = pair.Mode == "last";
                    if (pair.Mode != "first" && other.Down) { r.Send.AddRange(Ups(other)); other.Down = false; }
                    if (wins) r.Send.AddRange(h.Out); else h.Down = false;
                    return r;
                }
            }
            return h.Mapped ? new Result { Swallow = true, Send = h.Out.ToList() } : new Result();
        }

        static Result Repeat(Held h)
        {
            if (h.Dead || !h.Down) return new Result { Swallow = true };
            return h.Mapped ? new Result { Swallow = true, Send = { h.Out[h.Out.Length - 1] } } : new Result();
        }

        Result Release(Held h)
        {
            if (h.Dead) return new Result { Swallow = true };
            if (h.Pair != null && held.TryGetValue(h.Key == h.Pair.A ? h.Pair.B : h.Pair.A, out var other) && other.Pair != null && !other.Dead)
            {
                var r = new Result { Swallow = true };
                if (h.Down) r.Send.AddRange(Ups(h));
                if (!other.Down) { r.Send.AddRange(other.Out); other.Down = true; }
                return r;
            }
            if (!h.Down) return new Result { Swallow = true };
            return h.Mapped ? new Result { Swallow = true, Send = Ups(h).ToList() } : new Result();
        }

        static IEnumerable<Stroke> Ups(Held h) => h.Out.Reverse().Select(s => s.AsUp());

        string ComboOf(string name)
        {
            if (altGr) return null;
            var mods = new HashSet<string>(held.Values.Where(h => h.Down).SelectMany(h => h.Out).Where(s => s.Vk == 0).Select(s => Keys.NameOf(s.Code)).Where(Keys.IsMod));
            return string.Join(" + ", Keys.Mods.Where(mods.Contains).Concat(new[] { name }));
        }

        /// <summary>Modificatori che Windows vede premuti in questo momento.</summary>
        public List<Stroke> HeldMods() { lock (gate) return held.Values.Where(h => h.Down).SelectMany(h => h.Out).Where(s => s.Vk == 0 && Keys.IsMod(Keys.NameOf(s.Code))).ToList(); }

        /// <summary>Prima di staccarsi dalla tastiera: rilascia ciò che il programma sta tenendo premuto e dimentica tutto.</summary>
        public List<Stroke> ReleaseAll()
        {
            lock (gate)
            {
                var ups = held.Values.Where(h => h.Down && (h.Mapped || h.Pair != null)).SelectMany(Ups).ToList();
                held.Clear(); altGr = fakeCtrlSwallowed = false;
                return ups;
            }
        }
    }
}
