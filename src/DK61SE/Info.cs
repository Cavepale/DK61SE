using System;
using System.Diagnostics;

namespace DK61SE
{
    /// <summary>Dati condivisi tra programma e setup.</summary>
    static class Info
    {
        public const string GitHub = "https://github.com/Cavepale";
        /// <summary>Segnale con cui il setup chiede al programma aperto di chiudersi in ordine.</summary>
        public const string QuitSignal = "DK61SE-esci";
        /// <summary>"1" per 1.0.0, "1.2" per 1.2.0, "1.2.3" per 1.2.3.</summary>
        public static string Version
        {
            get { var v = typeof(Info).Assembly.GetName().Version; return v.Build > 0 ? v.ToString(3) : v.Minor > 0 ? v.ToString(2) : v.Major.ToString(); }
        }
        public static void OpenGitHub() => Open(GitHub);
        public static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); } catch (Exception) { /* nessun browser predefinito */ } }
    }
}
