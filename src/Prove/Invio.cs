using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using DK61SE;

/// <summary>Prova dell'invio vero: manda F13 e un Alt Gr con SendInput e li intercetta prima che arrivino ai programmi.</summary>
static class Invio
{
    delegate IntPtr Proc(int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr m, uint t);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    public static bool Run()
    {
        var seen = new List<string>(); Proc p = (c, w, l) =>
        {
            if (c == 0 && Marshal.ReadIntPtr(l, 16) == Sender.Tag) { int f = Marshal.ReadInt32(l, 8); seen.Add($"{Marshal.ReadInt32(l, 4):X}{((f & 1) != 0 ? "e" : "")}{((f & 0x80) != 0 ? "^" : "v")}{((f & 0x10) != 0 ? "i" : "")}"); return new IntPtr(1); }
            return CallNextHookEx(IntPtr.Zero, c, w, l);
        };
        // Il programma usa il suo ascolto insieme a questo: gli eventi generati non devono rientrare nel motore.
        int engine = 0; var mine = new Hook((k, d) => { Interlocked.Increment(ref engine); return new Result(); }, _ => { });
        bool on = mine.Start(); var h = SetWindowsHookEx(13, p, GetModuleHandle(null), 0);
        var t = Stopwatch.StartNew(); Sender.Send(new[] { Stroke.Key(0x64), Stroke.Key(0x64).AsUp(), Stroke.Key(0x15D), Stroke.Key(0x15D).AsUp() });
        while (t.ElapsedMilliseconds < 300) { Application.DoEvents(); Thread.Sleep(1); }
        UnhookWindowsHookEx(h); mine.Stop(); GC.KeepAlive(p);
        var got = string.Join(" ", seen); Console.WriteLine($"invio: ascolto={on} visti=[{got}]"); return on && got == "64vi 64^i 5Dev i".Replace("v i", "vi") + " 5De^i";
    }
}
