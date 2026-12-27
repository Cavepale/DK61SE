using System.Collections.Generic;
using System.Linq;

namespace DK61SE
{
    /// <summary>Un tasto da inviare: codice fisico (scancode) oppure, per i multimediali, codice virtuale.</summary>
    public struct Stroke
    {
        public int Scan; public bool Ext; public int Vk; public bool Up;
        public static Stroke Key(int code) => new Stroke { Scan = code & 0xFF, Ext = (code & 0x100) != 0 };
        public static Stroke Virtual(int vk) => new Stroke { Vk = vk };
        public Stroke AsUp() { var s = this; s.Up = true; return s; }
        public int Code => Scan | (Ext ? 0x100 : 0);
        public override string ToString() => (Vk != 0 ? "vk" + Vk.ToString("X") : Keys.NameOf(Code) ?? Code.ToString("X")) + (Up ? "^" : "v");
    }

    /// <summary>
    /// Nomi dei tasti usati dall'interfaccia e loro scancode (bit 0x100 = tasto esteso).
    /// Gli scancode indicano il tasto fisico, quindi non dipendono dalla lingua impostata in Windows.
    /// </summary>
    public static class Keys
    {
        public static readonly Dictionary<string, int> Code = new Dictionary<string, int>
        {
            ["Esc"] = 0x01, ["-"] = 0x0C, ["="] = 0x0D, ["Backspace"] = 0x0E, ["Tab"] = 0x0F, ["["] = 0x1A, ["]"] = 0x1B, ["Enter"] = 0x1C,
            ["Ctrl"] = 0x1D, [";"] = 0x27, ["'"] = 0x28, ["Shift"] = 0x2A, ["\\"] = 0x2B, [","] = 0x33, ["."] = 0x34, ["/"] = 0x35,
            ["Alt"] = 0x38, ["Spazio"] = 0x39, ["Caps"] = 0x3A, ["F11"] = 0x57, ["F12"] = 0x58, ["Win"] = 0x15B, ["Menu"] = 0x15D,
            ["Freccia su"] = 0x148, ["Freccia giù"] = 0x150, ["Freccia sinistra"] = 0x14B, ["Freccia destra"] = 0x14D,
            ["Canc"] = 0x153, ["Ins"] = 0x152, ["Home"] = 0x147, ["Fine"] = 0x14F, ["Pag su"] = 0x149, ["Pag giù"] = 0x151, ["Stamp"] = 0x137
        };
        public static readonly Dictionary<string, int> Media = new Dictionary<string, int>
        {
            ["Volume su"] = 0xAF, ["Volume giù"] = 0xAE, ["Muto"] = 0xAD, ["Play/Pausa"] = 0xB3, ["Brano dopo"] = 0xB0, ["Brano prima"] = 0xB1,
            ["Posta"] = 0xB4, ["Browser"] = 0xAC, ["Calcolatrice"] = 0, ["Questo PC"] = 0
        };
        public static readonly string[] Mods = { "Ctrl", "Alt", "Shift", "Win" };
        static readonly Dictionary<int, string> Names;
        /// <summary>Posizione sulla DK61SE ("riga-colonna") verso scancode. Il tasto Fn manca: il PC non lo vede.</summary>
        public static readonly Dictionary<string, int> Position = new Dictionary<string, int>();

        static Keys()
        {
            void Run(string names, int first) { foreach (var c in names) Code[c.ToString()] = first++; }
            Run("1234567890", 0x02); Run("QWERTYUIOP", 0x10); Run("ASDFGHJKL", 0x1E); Run("ZXCVBNM", 0x2C);
            for (int i = 1; i <= 10; i++) Code["F" + i] = 0x3A + i;
            Names = Code.ToDictionary(p => p.Value, p => p.Key);
            Names[0x11D] = "Ctrl"; Names[0x36] = "Shift"; Names[0x138] = "Alt"; Names[0x15C] = "Win";

            string[] rows =
            {
                "Esc 1 2 3 4 5 6 7 8 9 0 - = Backspace", "Tab Q W E R T Y U I O P [ ] \\", "Caps A S D F G H J K L ; ' Enter",
                "Shift Z X C V B N M , . / Shift", "Ctrl Win Alt Spazio Alt Menu Ctrl"
            };
            for (int y = 0; y < rows.Length; y++) { var r = rows[y].Split(' '); for (int x = 0; x < r.Length; x++) Position[y + "-" + x] = Code[r[x]]; }
            Position["3-11"] = 0x36; Position["4-4"] = 0x138; Position["4-6"] = 0x11D;
        }

        public static string NameOf(int code) => Names.TryGetValue(code, out var n) ? n : null;
        public static bool IsMod(string name) => name != null && Mods.Contains(name);
    }
}
