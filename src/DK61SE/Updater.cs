using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DK61SE
{
    public class Release { public Version Version; public string Name, Url, Sha256; public long Size; public string Text => Version.Build > 0 ? Version.ToString(3) : Version.ToString(2); }
    /// <summary>Il file scaricato non coincide con quello pubblicato.</summary>
    public class DamagedException : Exception { }

    /// <summary>
    /// Aggiornamenti dal repository GitHub del progetto. Si collega solo quando l'utente lo chiede e non invia alcun dato.
    /// Un file viene aperto soltanto se arriva da quel repository e se la sua impronta SHA-256 è quella pubblicata da GitHub.
    /// </summary>
    public static class Updater
    {
        const string Repo = "Cavepale/DK61SE", Api = "https://api.github.com/repos/" + Repo + "/releases/latest", Files = "https://github.com/" + Repo + "/releases/download/";
        const long MaxSize = 100 * 1024 * 1024;

        /// <summary>Legge la risposta di GitHub. Restituisce null se non c'è un setup valido.</summary>
        public static Release Parse(string json)
        {
            var r = Store.Parse<Dictionary<string, object>>(json);
            if (r == null || !(r.TryGetValue("tag_name", out var t) && t is string tag) || !Regex.IsMatch(tag, @"^v\d{1,4}(\.\d{1,4}){1,2}$")) return null;
            if (Flag(r, "draft") || Flag(r, "prerelease") || !(r.TryGetValue("assets", out var a) && a is System.Collections.ArrayList list)) return null;
            foreach (var x in list.OfType<Dictionary<string, object>>())
            {
                string Str(string k) => x.TryGetValue(k, out var v) ? v as string ?? "" : "";
                var digest = Regex.Match(Str("digest"), "^sha256:([0-9a-f]{64})$"); long size = x.TryGetValue("size", out var n) && (n is int || n is long) ? Convert.ToInt64(n) : 0;
                var name = "DK61SE-setup-" + tag + ".exe";
                if (Str("name") == name && Str("browser_download_url") == Files + tag + "/" + name && digest.Success && size > 0 && size <= MaxSize)
                    return new Release { Version = Normal(new Version(tag.Substring(1))), Name = name, Url = Files + tag + "/" + name, Sha256 = digest.Groups[1].Value, Size = size };
            }
            return null;
        }
        static bool Flag(Dictionary<string, object> r, string k) => r.TryGetValue(k, out var v) && v is bool b && b;
        /// <summary>1.3 e 1.3.0 sono la stessa versione.</summary>
        public static Version Normal(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        static HttpWebRequest Request(string url)
        {
            var q = (HttpWebRequest)WebRequest.Create(url);
            q.UserAgent = "DK61SE"; q.Timeout = q.ReadWriteTimeout = 15000; q.MaximumAutomaticRedirections = 5; q.AutomaticDecompression = DecompressionMethods.GZip;
            return q;
        }
        static HttpWebResponse Open(HttpWebRequest q)
        {
            var r = (HttpWebResponse)q.GetResponse();
            if (r.ResponseUri.Scheme != "https") { r.Dispose(); throw new WebException("https"); }
            return r;
        }

        /// <summary>L'ultima versione pubblicata, oppure null se non ce n'è nessuna utilizzabile.</summary>
        public static Release Latest()
        {
            var q = Request(Api); q.Accept = "application/vnd.github+json";
            using (var r = Open(q)) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
            {
                var b = new char[1024 * 1024]; int n = s.ReadBlock(b, 0, b.Length);
                return Parse(new string(b, 0, n));
            }
        }

        /// <summary>Scarica in una cartella temporanea nuova e controlla misura e impronta. Se qualcosa non torna cancella il file.</summary>
        public static string Download(Release u, Action<int> progress)
        {
            var dir = Path.Combine(Path.GetTempPath(), "DK61SE-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, u.Name);
            try
            {
                using (var r = Open(Request(u.Url))) using (var from = r.GetResponseStream()) using (var to = File.Create(path))
                {
                    var b = new byte[64 * 1024]; long done = 0; int last = -1;
                    for (int n; (n = from.Read(b, 0, b.Length)) > 0;)
                    {
                        done += n; if (done > u.Size) throw new DamagedException();
                        to.Write(b, 0, n); int p = (int)(done * 100 / u.Size); if (p != last) progress?.Invoke(last = p);
                    }
                }
                if (!Matches(path, u)) throw new DamagedException();
                return path;
            }
            catch { Discard(path); throw; }
        }

        public static bool Matches(string path, Release u)
        {
            using (var f = File.OpenRead(path)) return Matches(f, u);
        }
        static bool Matches(Stream f, Release u)
        {
            using (var h = SHA256.Create()) return f.Length == u.Size && BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").Equals(u.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Ricontrolla l'impronta tenendo il file bloccato in scrittura, poi apre il setup: tra controllo e avvio nessuno può sostituirlo.</summary>
        public static void Run(string path, Release u)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!Matches(f, u)) throw new DamagedException();
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = false })?.Dispose();
            }
        }

        public static void Discard(string path) { try { File.Delete(path); Directory.Delete(Path.GetDirectoryName(path)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { /* resta tra i file temporanei di Windows */ } }
    }
}
