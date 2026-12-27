using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DK61SE
{
    public class DeviceInfo { public string Path, Name; public int Pid, Feature, Output; }

    /// <summary>Accesso all'USB. Sostituibile nelle prove con una tastiera simulata.</summary>
    public interface IUsb
    {
        /// <summary>Solo lettura delle caratteristiche dichiarate: non invia nulla.</summary>
        List<DeviceInfo> Find();
        bool SetFeature(string path, byte[] data);
        byte[] Ask(string path, byte[] data);
        bool Write(string path, byte[] data);
    }

    public sealed class HidUsb : IUsb
    {
        [StructLayout(LayoutKind.Sequential)] struct IFACE { public int Size; public Guid Class; public int Flags; public IntPtr R; }
        [StructLayout(LayoutKind.Sequential)] struct ATTR { public int Size; public ushort Vid, Pid, Ver; }
        [StructLayout(LayoutKind.Sequential)] struct CAPS { public ushort Usage, UsagePage, Input, Output, Feature; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref ATTR a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out CAPS c);
        [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle h, byte[] b, int n);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int n);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IFACE o);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref IFACE i, IntPtr d, int n, out int need, IntPtr x);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string p, uint a, uint s, IntPtr sec, uint c, uint f, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, byte[] b, int n, IntPtr w, ref NativeOverlapped o);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetOverlappedResultEx(SafeFileHandle h, ref NativeOverlapped o, out int n, int ms, bool alert);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr o);

        static SafeFileHandle Open(string path, bool rw) => CreateFile(path, rw ? 0xC0000000 : 0, 3, IntPtr.Zero, 3, rw ? 0x40000080u : 0x80u, IntPtr.Zero);

        static IEnumerable<string> Paths()
        {
            HidD_GetHidGuid(out var g);
            var set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) yield break;
            try
            {
                var i = new IFACE { Size = Marshal.SizeOf(typeof(IFACE)) };
                for (int n = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, n, ref i); n++)
                {
                    SetupDiGetDeviceInterfaceDetail(set, ref i, IntPtr.Zero, 0, out int need, IntPtr.Zero);
                    var p = Marshal.AllocHGlobal(Math.Max(need, 8)); string path = null;
                    try { Marshal.WriteInt32(p, IntPtr.Size == 8 ? 8 : 6); if (SetupDiGetDeviceInterfaceDetail(set, ref i, p, need, out _, IntPtr.Zero)) path = Marshal.PtrToStringUni(p + 4); }
                    finally { Marshal.FreeHGlobal(p); }
                    if (path != null) yield return path;
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        public List<DeviceInfo> Find()
        {
            var found = new List<DeviceInfo>();
            foreach (var path in Paths().Where(Protocol.IsConfigPath))
                using (var h = Open(path, false))
                {
                    if (h.IsInvalid) continue;
                    var a = new ATTR { Size = Marshal.SizeOf(typeof(ATTR)) };
                    if (!HidD_GetAttributes(h, ref a) || a.Vid != Protocol.VendorId || !HidD_GetPreparsedData(h, out var pp)) continue;
                    CAPS c; int st; try { st = HidP_GetCaps(pp, out c); } finally { HidD_FreePreparsedData(pp); }
                    if (st != 0x110000) continue;
                    var b = new byte[256]; var name = HidD_GetProductString(h, b, b.Length) ? Encoding.Unicode.GetString(b).Split('\0')[0].Trim() : "";
                    found.Add(new DeviceInfo { Path = path, Name = name, Pid = a.Pid, Feature = c.Feature, Output = c.Output });
                }
            return found;
        }

        public bool SetFeature(string path, byte[] d) { using (var h = Open(path, true)) return !h.IsInvalid && HidD_SetFeature(h, d, d.Length); }
        public byte[] Ask(string path, byte[] d)
        {
            using (var h = Open(path, true)) { var b = (byte[])d.Clone(); return !h.IsInvalid && HidD_SetFeature(h, b, b.Length) && HidD_GetFeature(h, b, b.Length) ? b : null; }
        }
        public bool Write(string path, byte[] d)
        {
            using (var h = Open(path, true))
            {
                if (h.IsInvalid) return false;
                var o = new NativeOverlapped(); var pin = GCHandle.Alloc(d, GCHandleType.Pinned);
                try
                {
                    if (WriteFile(h, d, d.Length, IntPtr.Zero, ref o)) return true;
                    if (Marshal.GetLastWin32Error() != 997) return false;
                    if (GetOverlappedResultEx(h, ref o, out _, 3000, false)) return true;
                    CancelIoEx(h, IntPtr.Zero); GetOverlappedResultEx(h, ref o, out _, 1000, false); return false;
                }
                finally { pin.Free(); }
            }
        }
    }

    /// <summary>
    /// Custode della tastiera. Stati: "none" non trovata, "found" trovata ma da confermare (non si invia nulla), "ready" confermata.
    /// Tutti gli invii passano da qui, uno alla volta e ad almeno 100 ms di distanza come nel software originale.
    /// </summary>
    public sealed class Board
    {
        readonly IUsb usb; readonly object gate = new object();
        DeviceInfo dev; string last; DateTime sent = DateTime.MinValue; byte[] wanted; bool busy;
        public string State { get; private set; } = "none";
        public string Name => dev?.Name; public int Pid => dev?.Pid ?? 0;
        public string Firmware { get; private set; }
        public Board(IUsb usb) { this.usb = usb; }

        /// <summary>Ricontrolla cosa è collegato. Restituisce true se lo stato è cambiato.</summary>
        public bool Refresh(int confirmedPid)
        {
            var ok = usb.Find().Where(d => d.Feature == Protocol.Length).ToList();
            lock (gate)
            {
                var before = State + dev?.Path;
                var d = ok.FirstOrDefault(x => x.Pid == confirmedPid) ?? ok.FirstOrDefault();
                if (d?.Path != dev?.Path) { last = null; Firmware = null; wanted = null; }
                dev = d; State = d == null ? "none" : confirmedPid != 0 && d.Pid == confirmedPid ? "ready" : "found";
                return before != State + dev?.Path;
            }
        }

        public string ReadVersion()
        {
            lock (gate)
            {
                if (State != "ready") return null;
                Pace(); var r = usb.Ask(dev.Path, Check(Protocol.AskVersion()));
                return Firmware = r == null || r[1] == 0xF1 && r[2] == 0 ? null : r[1].ToString("X2") + r[2].ToString("X2");
            }
        }

        /// <summary>Chiede un effetto. Le richieste ravvicinate si fondono: parte solo l'ultima, e mai due volte uguale.</summary>
        public void Lights(int fx, int b, int s, Action<bool> done = null)
        {
            var m = Protocol.Lights(fx, b, s);
            lock (gate) { if (State != "ready") return; wanted = m; if (busy) return; busy = true; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                while (true)
                    lock (gate)
                    {
                        if (wanted == null || State != "ready") { busy = false; return; }
                        var x = wanted; wanted = null; var id = BitConverter.ToString(x);
                        if (id == last) continue;
                        Pace(); bool ok = usb.SetFeature(dev.Path, Check(x)); if (ok) last = id; done?.Invoke(ok);
                    }
            });
        }

        public bool FactoryLights()
        {
            lock (gate)
            {
                if (State != "ready" || dev.Output != Protocol.Length) return false;
                Pace(); last = null; wanted = null; return usb.Write(dev.Path, Check(Protocol.FactoryLights()));
            }
        }

        void Pace() { var wait = 100 - (DateTime.UtcNow - sent).TotalMilliseconds; if (wait > 0) Thread.Sleep((int)Math.Min(100, wait) + 1); sent = DateTime.UtcNow; }
        static byte[] Check(byte[] m) => Protocol.Allowed(m) ? m : throw new InvalidOperationException("Messaggio non previsto: invio bloccato");
    }
}
