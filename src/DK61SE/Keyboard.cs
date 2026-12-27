using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace DK61SE
{
    /// <summary>Invio dei tasti con la funzione standard di Windows (SendInput). Ogni evento porta la firma del programma.</summary>
    public static class Sender
    {
        /// <summary>"DK61": rende riconoscibili gli eventi generati da qui, anche ad altri programmi.</summary>
        public static readonly IntPtr Tag = new IntPtr(0x444B3631);

        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint Type; [FieldOffset(8)] public KEYBDINPUT Key; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] items, int size);

        public static void Send(IList<Stroke> strokes)
        {
            if (strokes.Count == 0) return;
            var a = strokes.Select(s => new INPUT { Type = 1, Key = new KEYBDINPUT { Vk = (ushort)s.Vk, Scan = (ushort)s.Scan, Extra = Tag, Flags = (s.Vk == 0 ? 8u : 0u) | (s.Ext || s.Vk != 0 ? 1u : 0u) | (s.Up ? 2u : 0u) } }).ToArray();
            SendInput((uint)a.Length, a, Marshal.SizeOf(typeof(INPUT)));
        }

        /// <summary>Codice virtuale non assegnato: evita che Alt o Win, rilasciati da soli, aprano un menu.</summary>
        public static readonly Stroke[] Mask = { Stroke.Virtual(0xE8), Stroke.Virtual(0xE8).AsUp() };
    }

    /// <summary>
    /// Ascolto dei tasti con l'hook standard di Windows, su un thread dedicato. Nessuna DLL entra negli altri programmi.
    /// I tasti non vengono salvati né registrati da nessuna parte.
    /// </summary>
    public sealed class Hook : IDisposable
    {
        delegate IntPtr Proc(int code, IntPtr wp, IntPtr lp);
        [StructLayout(LayoutKind.Sequential)] struct KBDLL { public uint Vk, Scan, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr Hwnd; public uint Message; public IntPtr W, L; public uint Time; public int X, Y; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr wp, IntPtr lp);
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        readonly Func<int, bool, Result> onKey; readonly Action<string> onCommand;
        readonly Proc proc; Thread thread; uint id; IntPtr handle;
        public bool Active => thread != null;

        public Hook(Func<int, bool, Result> onKey, Action<string> onCommand) { this.onKey = onKey; this.onCommand = onCommand; proc = Callback; }

        public bool Start()
        {
            if (thread != null) return true;
            var ready = new ManualResetEventSlim();
            thread = new Thread(() =>
            {
                PeekMessage(out _, IntPtr.Zero, 0, 0, 0);
                id = GetCurrentThreadId();
                handle = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
                ready.Set();
                if (handle == IntPtr.Zero) return;
                while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
                UnhookWindowsHookEx(handle); handle = IntPtr.Zero;
            }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Tastiera" };
            thread.Start(); ready.Wait();
            if (handle == IntPtr.Zero) { thread = null; return false; }
            return true;
        }

        public void Stop()
        {
            if (thread == null) return;
            PostThreadMessage(id, 0x12, IntPtr.Zero, IntPtr.Zero);
            thread.Join(1000); thread = null;
        }
        public void Dispose() => Stop();

        IntPtr Callback(int code, IntPtr wp, IntPtr lp)
        {
            if (code == 0)
            {
                var k = (KBDLL)Marshal.PtrToStructure(lp, typeof(KBDLL));
                // Si lavora solo sui tasti premuti davvero: quelli generati da programmi, compreso questo, passano intatti.
                if ((k.Flags & 0x10) == 0 && k.Scan != 0)
                {
                    var r = onKey(Engine.Normalize((int)k.Scan, (k.Flags & 1) != 0), (k.Flags & 0x80) == 0);
                    if (r.MaskMenu) Sender.Send(Sender.Mask);
                    Sender.Send(r.Send);
                    if (r.Command != null) ThreadPool.QueueUserWorkItem(_ => onCommand(r.Command));
                    if (r.Swallow) return new IntPtr(1);
                }
            }
            return CallNextHookEx(handle, code, wp, lp);
        }
    }

    /// <summary>Esegue una macro alla volta. Rilascia sempre i tasti rimasti premuti, anche se viene interrotta.</summary>
    public sealed class MacroRunner
    {
        readonly Action<IList<Stroke>> send; readonly Func<List<Stroke>> mods;
        readonly object gate = new object(); CancellationTokenSource stop; string running; Thread thread;
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
        public MacroRunner(Action<IList<Stroke>> send, Func<List<Stroke>> mods) { this.send = send; this.mods = mods; }

        /// <summary>Avvia la macro; se è già in corso la ferma.</summary>
        public void Toggle(Macro m)
        {
            lock (gate)
            {
                if (running != null) { bool same = running == m.name; Stop(); if (same) return; }
                if (m.steps.Count == 0) return;
                var c = stop = new CancellationTokenSource(); running = m.name;
                var steps = m.steps.ToArray(); int rep = m.rep;
                thread = new Thread(() => { try { Run(steps, rep, c.Token); } finally { lock (gate) if (stop == c) running = null; } }) { IsBackground = true, Name = "Macro" };
                thread.Start();
            }
        }

        public void Stop() { lock (gate) { stop?.Cancel(); running = null; } }
        public void StopAndWait() { Thread t; lock (gate) { t = thread; Stop(); } t?.Join(500); }

        void Run(object[][] steps, int rep, CancellationToken c)
        {
            var down = new List<int>();
            timeBeginPeriod(1);
            try
            {
                // Se la macro parte da Ctrl + Alt + R, si aspetta che Ctrl e Alt vengano lasciati: altrimenti ogni tasto diventerebbe una combinazione.
                for (int i = 0; i < 100 && mods().Count > 0; i++) if (c.WaitHandle.WaitOne(10)) return;
                var left = mods(); if (left.Count > 0) send(Sender.Mask.Concat(left.Select(s => s.AsUp())).ToList());
                for (int r = 0; r < rep; r++)
                {
                    foreach (var s in steps)
                    {
                        if (c.IsCancellationRequested) return;
                        if ((string)s[0] == "w") { if (c.WaitHandle.WaitOne(Convert.ToInt32(s[1]))) return; continue; }
                        int code = Keys.Code[(string)s[1]]; bool up = (string)s[0] == "u";
                        if (up) down.Remove(code); else if (!down.Contains(code)) down.Add(code);
                        var k = Stroke.Key(code); send(new[] { up ? k.AsUp() : k });
                    }
                    // Una macro senza attese ripetuta 999 volte non deve bloccare il PC.
                    if (rep > 1 && c.WaitHandle.WaitOne(1)) return;
                }
            }
            finally { if (down.Count > 0) send(down.AsEnumerable().Reverse().Select(k => Stroke.Key(k).AsUp()).ToList()); timeEndPeriod(1); }
        }
    }
}
