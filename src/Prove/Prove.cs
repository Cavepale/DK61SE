using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using DK61SE;

static class Prove
{
    static int ok, bad;
    static void Eq(string what, object got, object want) { if (Equals(got?.ToString(), want?.ToString())) ok++; else { bad++; Console.WriteLine($"NO  {what}\n    atteso:   {want}\n    ottenuto: {got}"); } }

    /// <summary>Windows in miniatura: applica ciò che arriva e ricorda quali tasti vede premuti.</summary>
    class Pc
    {
        public Engine E = new Engine(); public Data D = Store.NewData(); public HashSet<string> Down = new HashSet<string>(); public List<string> Log = new List<string>(); public string Cmd;
        public Profile P => D.profiles[D.p];
        public Pc Set() { D = Store.Clean(D); E.Configure(D); return this; }
        void Apply(Stroke s) { var n = (s.Vk != 0 ? "vk" + s.Vk : s.Code.ToString()); if (s.Up) Down.Remove(n); else Down.Add(n); Log.Add(s.ToString()); }
        public Pc Raw(int code, bool down) { var r = E.OnKey(code, down); if (r.Command != null) Cmd = r.Command; foreach (var s in r.Send) Apply(s); if (!r.Swallow && code != Engine.FakeCtrl) { var s = Stroke.Key(code); Apply(down ? s : s.AsUp()); } return this; }
        public Pc D_(string k) => Raw(Keys.Code[k], true); public Pc U(string k) => Raw(Keys.Code[k], false);
        public string Take() { var s = string.Join(" ", Log); Log.Clear(); return s; }
        public string TakeCmd() { var c = Cmd; Cmd = null; return c; }
    }

    static void Tasti()
    {
        var p = new Pc().Set();
        Eq("tasto normale passa", p.D_("A").D_("A").U("A").Take(), "Av Av A^");
        p.P.map["2-0"] = new[] { "key", "Ctrl" }; p.P.map["3-1"] = new[] { "combo", "Ctrl + Shift + S" }; p.P.map["4-1"] = new[] { "off", "Disattivato" }; p.P.map["0-12"] = new[] { "media", "Volume su" }; p.P.map["0-1"] = new[] { "media", "Calcolatrice" }; p.Set();
        Eq("Caps diventa Ctrl", p.D_("Caps").D_("C").U("C").U("Caps").Take(), "Ctrlv Cv C^ Ctrl^");
        Eq("combinazione con ripetizione", p.D_("Z").D_("Z").U("Z").Take(), "Ctrlv Shiftv Sv Sv S^ Shift^ Ctrl^");
        Eq("tasto spento", p.D_("Win").D_("Win").U("Win").Take(), "");
        Eq("volume", p.D_("=").U("=").Take(), "vkAFv vkAF^");
        Eq("calcolatrice", p.D_("1").U("1").Take() + p.TakeCmd(), "run:Calcolatrice");
        p.P.on.map = false; p.Set(); Eq("interruttore tasti spento", p.D_("Caps").U("Caps").Take(), "Capsv Caps^");
        p.P.on.map = true; p.Set(); p.D_("Caps"); p.D.p = 1; p.Set(); Eq("cambio profilo a tasto premuto: il rilascio è giusto", p.U("Caps").Take(), "Ctrlv Ctrl^");
        Eq("destra e sinistra distinte", Keys.Position["4-6"] + "/" + Keys.Position["4-0"] + "/" + Keys.Position["3-11"], "285/29/54");
        Eq("Shift destro con e senza bit esteso", Engine.Normalize(0x36, true) == Engine.Normalize(0x36, false), true);
        Eq("60 posizioni, senza Fn", Keys.Position.Count, 60);
    }

    static void Snap()
    {
        var p = new Pc(); p.P.snap.on = true; p.Set();
        Eq("ultimo: D vince, poi torna A", p.D_("A").D_("D").D_("D").U("D").U("A").Take(), "Av A^ Dv Dv D^ Av A^");
        Eq("ultimo: lascio prima A", p.D_("A").D_("D").U("A").U("D").Take(), "Av A^ Dv D^");
        Eq("coppie indipendenti", p.D_("W").D_("A").D_("D").U("D").U("A").U("W").Take(), "Wv Av A^ Dv D^ Av A^ W^");
        p.P.snap.mode = "first"; p.Set(); Eq("primo: D aspetta", p.D_("A").D_("D").D_("D").U("A").U("D").Take(), "Av A^ Dv D^");
        p.P.snap.mode = "none"; p.Set(); Eq("si annullano", p.D_("A").D_("D").U("D").U("A").Take(), "Av A^ Av A^");
        p.P.snap.mode = "last"; p.P.map["2-1"] = new[] { "key", "Freccia sinistra" }; p.Set(); Eq("con tasto modificato", p.D_("A").D_("D").U("D").U("A").Take(), "Freccia sinistrav Freccia sinistra^ Dv D^ Freccia sinistrav Freccia sinistra^");
        p.P.map["2-1"] = new[] { "off", "" }; p.Set(); Eq("con tasto spento la coppia non vale", p.D_("A").D_("D").U("A").U("D").Take(), "Dv D^");
        p = new Pc(); p.P.snap.on = true; p.P.snap.pairs[0].on = false; p.Set(); Eq("coppia spenta", p.D_("A").D_("D").U("D").U("A").Take(), "Av Dv D^ A^");
        p.P.snap.on = false; p.Set(); Eq("Snap Key spento", p.D_("W").D_("S").U("S").U("W").Take(), "Wv Sv S^ W^");
        p = new Pc(); p.P.snap.on = true; p.Set(); p.E.Suspended = true; Eq("sospeso", p.D_("A").D_("D").U("D").U("A").Take(), "Av Dv D^ A^");
    }

    static void Scorciatoie()
    {
        var p = new Pc(); p.D.macros.Add(new Macro { name = "Uno", key = "Ctrl + Alt + R", steps = { new object[] { "d", "Q" }, new object[] { "u", "Q" } } }); p.P.map["1-4"] = new[] { "macro", "Uno" }; p.Set();
        p.D_("Ctrl").D_("Alt"); p.Take(); p.D_("2").D_("2").U("2"); Eq("profilo 2", p.TakeCmd() + p.Take(), "p:1");
        p.D_("R").U("R"); Eq("macro da scorciatoia", p.TakeCmd() + p.Take(), "m:0"); p.U("Alt").U("Ctrl"); p.Take();
        p.D_("R").D_("R").U("R"); Eq("macro da tasto", p.TakeCmd() + p.Take(), "macro:Uno");
        p.D_("Ctrl").D_("Shift").D_("Alt").D_("2"); Eq("modificatori in più: non è la scorciatoia", p.TakeCmd(), null); p.U("2").U("Alt").U("Shift").U("Ctrl"); p.Take();
        p.Raw(Engine.FakeCtrl, true).Raw(0x138, true).D_("2").U("2").Raw(Engine.FakeCtrl, false).Raw(0x138, false); Eq("AltGr non fa partire scorciatoie", p.TakeCmd(), null); p.Take();
        p.E.Suspended = true; p.D_("Ctrl").D_("Alt").D_("2").U("2"); Eq("da sospeso i profili non cambiano", p.TakeCmd(), null); p.D_("0").U("0"); Eq("da sospeso si può riattivare", p.TakeCmd(), "sus"); p.U("Alt").U("Ctrl"); p.Take();
        p.E.Suspended = false; p.E.Paused = true; p.D_("R").U("R"); Eq("mentre l'interfaccia registra passa tutto", p.Take() + p.TakeCmd(), "Rv R^");
        p.E.Paused = false; p.P.map["2-0"] = new[] { "key", "Ctrl" }; p.Set(); p.D_("Caps").D_("Alt").D_("0"); Eq("un tasto diventato Ctrl vale come Ctrl", p.TakeCmd(), "sus");
    }

    /// <summary>Sequenze casuali con cambi di profilo, sospensioni e distacchi: alla fine Windows non deve vedere nessun tasto premuto.</summary>
    static void Casuali()
    {
        var names = Keys.Code.Keys.ToArray(); var pos = Keys.Position.Keys.ToArray(); int stuck = 0, order = 0; const int Runs = 20000;
        for (int seed = 0; seed < Runs; seed++)
        {
            var r = new Random(seed); var p = new Pc();
            foreach (var q in p.D.profiles)
            {
                for (int i = r.Next(12); i > 0; i--) { var k = pos[r.Next(pos.Length)]; switch (r.Next(4)) { case 0: q.map[k] = new[] { "combo", "Ctrl + Shift + " + names[r.Next(names.Length)] }; break; case 1: q.map[k] = new[] { "off", "" }; break; case 2: q.map[k] = new[] { "media", "Muto" }; break; default: q.map[k] = new[] { "key", names[r.Next(names.Length)] }; break; } }
                q.snap.on = r.Next(3) > 0; q.snap.mode = new[] { "last", "first", "none" }[r.Next(3)];
            }
            p.Set(); var down = new List<int>(); var pool = new[] { "2-1", "2-3", "1-2", "2-2", "4-0", "4-2", "4-4", "0-1", "0-2", "0-10", pos[r.Next(60)], pos[r.Next(60)] }.Select(k => Keys.Position[k]).Distinct().ToArray();
            for (int i = 0; i < 60; i++)
            {
                int k = pool[r.Next(pool.Length)];
                if (r.Next(12) == 0) { p.D.p = r.Next(4); p.Set(); } else if (r.Next(25) == 0) p.E.Suspended = !p.E.Suspended; else if (r.Next(40) == 0) p.E.Paused = !p.E.Paused;
                else if (down.Contains(k) && r.Next(3) > 0) { p.Raw(k, false); down.Remove(k); } else { p.Raw(k, true); if (!down.Contains(k)) down.Add(k); }
            }
            if (r.Next(2) == 0) { foreach (var k in down.OrderBy(_ => r.Next())) p.Raw(k, false); if (p.Down.Count > 0) { stuck++; if (stuck < 3) Console.WriteLine("    seme " + seed + ": " + string.Join(",", p.Down)); } }
            else
            {
                var ups = p.E.ReleaseAll(); foreach (var s in ups) p.Down.Remove(s.Vk != 0 ? "vk" + s.Vk : s.Code.ToString());
                foreach (var k in down) p.Down.Remove(k.ToString()); if (p.Down.Count > 0) order++;
            }
        }
        Eq($"{Runs} sequenze casuali: tasti incastrati dopo il rilascio", stuck, 0); Eq("tasti incastrati dopo il distacco", order, 0);
        int both = 0; for (int seed = 0; seed < 5000; seed++) { var r = new Random(seed); var p = new Pc(); p.P.snap.on = true; p.P.snap.mode = new[] { "last", "first", "none" }[seed % 3]; p.Set(); int[] ad = { 0x1E, 0x20 }; for (int i = 0; i < 40; i++) { p.Raw(ad[r.Next(2)], r.Next(2) == 0); if (p.Down.Contains("30") && p.Down.Contains("32")) both++; } }
        Eq("Snap Key: A e D mai premuti insieme", both, 0);
    }

    static void Lingue()
    {
        foreach (var t in L.All) { Eq("due traduzioni: " + t.Key, t.Value.Length == 2 && t.Value.All(x => x.Trim() != ""), true); Eq("stessi segnaposto: " + t.Key, t.Value.All(x => x.Contains("{0}") == t.Key.Contains("{0}")), true); }
        var tmp = Path.Combine(Path.GetTempPath(), "dk61se-prova-" + Guid.NewGuid()); Environment.SetEnvironmentVariable("DK61SE_DATI", tmp); Directory.CreateDirectory(tmp); var f = Path.Combine(tmp, "impostazioni.json");
        try
        {
            var s = Store.Load(); Eq("prima volta: inglese", s.opt.lang + " " + s.data.profiles[0].name, "en Profile 1");
            File.WriteAllText(f, "{\"version\":1,\"opt\":{\"lang\":\"zh\"}}"); s = Store.Load(); Eq("lingua scelta nel setup", s.opt.lang + " " + s.data.profiles[0].name, "zh 配置 1");
            File.WriteAllText(f, "{\"version\":1,\"data\":{\"p\":0,\"profiles\":[{\"name\":\"Gioco\"}]},\"opt\":{\"theme\":\"light\",\"pid\":7}}"); s = Store.Load(); Eq("chi aveva la 1.1 resta in italiano", s.opt.lang + s.opt.theme + s.opt.pid + s.data.profiles[0].name, "itlight7Gioco");
            s.opt.lang = "xx"; Store.Fix(s); Eq("lingua sconosciuta: inglese", s.opt.lang, "en");
        }
        finally { Directory.Delete(tmp, true); L.Current = "it"; }
    }

    static void Aggiornamenti()
    {
        string J(string tag = "v1.3", string name = null, string url = null, string dig = null, string size = "10", string extra = "") => "{\"tag_name\":\"" + tag + "\"" + extra + ",\"assets\":[{\"name\":\"altro.exe\"},{\"name\":\"" + (name ?? "DK61SE-setup-" + tag + ".exe") + "\",\"size\":" + size + ",\"digest\":\"" + (dig ?? "sha256:" + new string('a', 64)) + "\",\"browser_download_url\":\"" + (url ?? "https://github.com/Cavepale/DK61SE/releases/download/" + tag + "/DK61SE-setup-" + tag + ".exe") + "\"}]}";
        var ok1 = Updater.Parse(J()); Eq("versione letta", ok1.Text + " " + ok1.Size, "1.3 10"); Eq("1.10 è più nuova di 1.9", Updater.Parse(J("v1.10")).Version > Updater.Parse(J("v1.9")).Version, true);
        Eq("1.3 e 1.3.0 uguali", ok1.Version > Updater.Normal(new Version("1.3.0.0")), false); Eq("1.3.1 più nuova", Updater.Parse(J("v1.3.1")).Text, "1.3.1");
        foreach (var x in new Dictionary<string, string> { ["altro sito"] = J(url: "https://esempio.test/DK61SE-setup-v1.3.exe"), ["altro repository"] = J(url: "https://github.com/altri/DK61SE/releases/download/v1.3/DK61SE-setup-v1.3.exe"), ["http"] = J(url: "http://github.com/Cavepale/DK61SE/releases/download/v1.3/DK61SE-setup-v1.3.exe"), ["senza impronta"] = J(dig: ""), ["impronta strana"] = J(dig: "md5:abc"), ["enorme"] = J(size: "999999999999"), ["vuoto"] = J(size: "0"), ["nome diverso"] = J(name: "x.exe"), ["tag strano"] = J("v1.3/../x"), ["bozza"] = J(extra: ",\"draft\":true"), ["anteprima"] = J(extra: ",\"prerelease\":true"), ["nessun file"] = "{\"tag_name\":\"v9.9\",\"assets\":[]}", ["altro json"] = "{}" }) Eq("rifiutato: " + x.Key, Updater.Parse(x.Value), null);
        var f = Path.GetTempFileName(); try { File.WriteAllText(f, "abc"); var u = new Release { Size = 3, Sha256 = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad" }; Eq("impronta giusta", Updater.Matches(f, u), true); File.WriteAllText(f, "abd"); Eq("un byte diverso: rifiutato", Updater.Matches(f, u), false); bool stopped = false; try { Updater.Run(f, u); } catch (DamagedException) { stopped = true; } Eq("file alterato: non si apre", stopped, true); } finally { File.Delete(f); }
    }

    /// <summary>Prova in rete, a parte: scarica l'ultima versione pubblicata senza aprirla.</summary>
    static int InRete()
    {
        var u = Updater.Latest(); Console.WriteLine($"ultima: {u.Text}, {u.Size} byte"); int p = 0; var f = Updater.Download(u, x => p = x); Console.WriteLine($"scaricato e verificato: {File.Exists(f)}, {p}%"); Updater.Discard(f);
        u.Sha256 = new string('0', 64); try { Updater.Download(u, null); Console.WriteLine("NO: impronta falsa accettata"); return 1; } catch (DamagedException) { Console.WriteLine("impronta falsa: rifiutato"); }
        return 0;
    }

    static void Dati()
    {
        L.Current = "it";
        var d = Store.Clean(Store.Parse<Data>("{\"p\":99,\"profiles\":[{\"name\":\"\",\"fx\":77,\"b\":-3,\"s\":9,\"map\":{\"9-9\":[\"key\",\"A\"],\"2-1\":[\"key\",\"Boh\"],\"2-2\":[\"macro\",\"Persa\"],\"2-3\":[\"key\",\"Canc\"],\"4-7\":[\"key\",\"A\"]},\"snap\":{\"mode\":\"x\",\"pairs\":[{\"a\":\"2-1\",\"b\":\"2-1\"},{\"a\":\"2-1\",\"b\":\"2-3\"},{\"a\":\"2-1\",\"b\":\"2-4\"}]}},null],\"macros\":[{\"name\":\"M\",\"rep\":99999,\"steps\":[[\"w\",\"abc\"],[\"w\",999999],[\"d\",\"Boh\"],[\"d\",\"A\"],[],null]},{\"name\":\"M\"}]}"));
        var q = d.profiles[0]; Eq("file rovinato: ripulito", $"{d.p} {q.name} {q.fx} {q.b} {q.s} {string.Join(",", q.map.Keys)} {q.snap.mode} {q.snap.pairs.Count} {d.macros[0].rep} {d.macros[0].steps.Count} {d.macros[1].name}", "0 Profilo 18 0 2 2-3 last 1 999 2 M 2");
        Eq("file vuoto: 4 profili nuovi", Store.Clean(null).profiles.Count, 4);
        var tmp = Path.Combine(Path.GetTempPath(), "dk61se-prova-" + Guid.NewGuid()); Environment.SetEnvironmentVariable("DK61SE_DATI", tmp);
        try
        {
            var s = Store.Load(); s.opt.lang = "it"; s.data.profiles[0].name = "Prova è €"; s.opt.pid = 5; Store.Save(s); s.data.profiles[0].name = "Seconda"; Store.Save(s); Eq("salva e rilegge", Store.Load().data.profiles[0].name + Store.Load().opt.pid, "Seconda5");
            File.WriteAllText(Path.Combine(tmp, "impostazioni.json"), "{rotto"); Eq("file danneggiato: usa la copia", Store.Load().data.profiles[0].name, "Prova è €");
        }
        finally { Directory.Delete(tmp, true); }
        for (int i = 0; i < 300; i++) d.profiles.Add(new Profile { name = "x" }); Eq("oltre 300 profili", Store.Clean(d).profiles.Select(x => x.name).Distinct().Count(), 301);
    }

    class FakeUsb : IUsb
    {
        public List<DeviceInfo> L = new List<DeviceInfo>(); public List<string> Sent = new List<string>(); public List<long> At = new List<long>(); readonly Stopwatch w = Stopwatch.StartNew();
        void Add(string k, byte[] d) { lock (Sent) { Sent.Add(k + BitConverter.ToString(d)); At.Add(w.ElapsedMilliseconds); } }
        public List<DeviceInfo> Find() => L.ToList(); public bool SetFeature(string p, byte[] d) { Add("F ", d); return true; }
        public byte[] Ask(string p, byte[] d) { Add("? ", d); return new byte[] { 7, 1, 0x12, 0, 0, 0, 0, 0 }; } public bool Write(string p, byte[] d) { Add("W ", d); return true; }
    }
    static void Usb()
    {
        var u = new FakeUsb(); var b = new Board(u); b.Refresh(0); Eq("niente tastiera", b.State, "none");
        u.L.Add(new DeviceInfo { Path = "x", Pid = 0x1234, Feature = 65, Output = 8 }); b.Refresh(0); Eq("report di misura diversa: ignorata", b.State, "none");
        u.L[0].Feature = 8; b.Refresh(0); b.Lights(3, 5, 1); b.ReadVersion(); b.FactoryLights(); Thread.Sleep(150); Eq("non confermata: zero invii", b.State + u.Sent.Count, "found0");
        b.Refresh(0x9999); Eq("PID diverso da quello confermato: da confermare", b.State, "found");
        b.Refresh(0x1234); Eq("confermata", b.State + b.ReadVersion(), "ready0112");
        for (int i = 0; i < 50; i++) b.Lights(3, i % 6, 1); b.Lights(3, 5, 1); Thread.Sleep(500); b.Lights(3, 5, 1); Thread.Sleep(200);
        Eq("51 richieste veloci: pochi invii, l'ultimo è quello giusto", (u.Sent.Count <= 4) + " " + u.Sent.Last(), "True F 07-FF-FF-03-05-01-00-00");
        Eq("ripristino", b.FactoryLights() + u.Sent.Last(), "TrueW 07-F0-AA-00-00-00-00-00");
        Eq("almeno 100 ms tra gli invii", u.At.Zip(u.At.Skip(1), (x, y) => y - x).All(x => x >= 98), true);
        u.L[0].Output = 64; b.Refresh(0x1234); int n = u.Sent.Count; Eq("ripristino rifiutato se la misura non torna", b.FactoryLights() + "" + (u.Sent.Count - n), "False0");
        u.L.Clear(); b.Refresh(0x1234); b.Lights(1, 1, 1); Thread.Sleep(50); Eq("scollegata: zero invii", b.State + (u.Sent.Count - n), "none0");
        Eq("percorso giusto", Protocol.IsConfigPath(@"\\?\HID#VID_1A2C&PID_7FFF&MI_01&Col07#8&1#{x}"), true);
        Eq("altre interfacce rifiutate", new[] { @"hid#vid_1a2c&pid_1&mi_00#", @"hid#vid_1a2c&pid_1&mi_01&col01#", @"hid#vid_046d&pid_1&mi_01&col07#" }.Any(Protocol.IsConfigPath), false);
        var r = new Random(1); int pass = 0; for (int i = 0; i < 2000000; i++) { var m = new byte[8]; r.NextBytes(m); m[0] = 7; if (Protocol.Allowed(m)) pass++; } Eq("2 milioni di messaggi casuali: nessuno passa", pass, 0);
        int good = 0; for (int f = 0; f < 19; f++) for (int x = 0; x < 6; x++) for (int s = 0; s < 3; s++) if (Protocol.Allowed(Protocol.Lights(f, x, s))) good++; Eq("tutti gli effetti validi passano", good, 342);
    }

    static void MacroProve()
    {
        var log = new List<string>(); var held = new List<Stroke>(); var run = new MacroRunner(s => { lock (log) log.AddRange(s.Select(x => x.ToString())); }, () => { lock (held) return held.ToList(); });
        string Take() { lock (log) { var s = string.Join(" ", log); log.Clear(); return s; } }
        var m = new Macro { name = "a", rep = 2, steps = { new object[] { "d", "Shift" }, new object[] { "w", 20 }, new object[] { "d", "A" }, new object[] { "u", "A" }, new object[] { "u", "Shift" } } };
        run.Toggle(m); Thread.Sleep(200); Eq("macro ripetuta 2 volte", Take(), "Shiftv Av A^ Shift^ Shiftv Av A^ Shift^");
        var l = new Macro { name = "b", rep = 999, steps = { new object[] { "d", "W" }, new object[] { "w", 5000 }, new object[] { "u", "W" } } };
        run.Toggle(l); Thread.Sleep(80); run.Toggle(l); Thread.Sleep(80); Eq("fermata a metà: rilascia il tasto", Take(), "Wv W^");
        run.Toggle(l); Thread.Sleep(80); run.StopAndWait(); Eq("spegnimento: rilascia il tasto", Take(), "Wv W^");
        held.Add(Stroke.Key(Keys.Code["Ctrl"])); run.Toggle(m); Thread.Sleep(100); Eq("aspetta che lasci Ctrl", Take(), ""); lock (held) held.Clear(); Thread.Sleep(200); Eq("poi parte", Take().StartsWith("Shiftv"), true);
    }

    static void Velocita()
    {
        var p = new Pc(); p.P.snap.on = true; p.Set(); var w = Stopwatch.StartNew(); for (int i = 0; i < 200000; i++) { p.E.OnKey(0x1E, true); p.E.OnKey(0x20, true); p.E.OnKey(0x20, false); p.E.OnKey(0x1E, false); }
        double us = w.Elapsed.TotalMilliseconds * 1000 / 800000; Eq($"decisione per tasto: {us:F2} microsecondi", us < 50, true); Console.WriteLine($"    tempo per tasto: {us:F2} microsecondi");
    }

    static int Main(string[] a)
    {
        if (a.Length > 0 && a[0] == "rete") return InRete();
        if (a.Length > 0) return Invio.Run() ? 0 : 1;
        foreach (var t in new Action[] { Tasti, Snap, Scorciatoie, Casuali, Lingue, Aggiornamenti, Dati, Usb, MacroProve, Velocita }) { var w = Stopwatch.StartNew(); int b = bad, o = ok; try { t(); } catch (Exception e) { bad++; Console.WriteLine("ERRORE " + e); } Console.WriteLine($"{(bad == b ? "ok " : "NO ")} {t.Method.Name}: {ok - o} controlli, {w.ElapsedMilliseconds} ms"); }
        Console.WriteLine($"\n{ok} superati, {bad} falliti"); return bad == 0 ? 0 : 1;
    }
}
