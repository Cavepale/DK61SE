using System;

namespace DK61SE
{
    /// <summary>
    /// Gli unici tre messaggi che il programma sa inviare alla tastiera, identici a quelli del software originale.
    /// Sono di 8 byte. Non esiste alcun comando per il firmware.
    /// </summary>
    public static class Protocol
    {
        public const int VendorId = 0x1A2C, Length = 8, Effects = 19;
        public static byte[] Lights(int effect, int brightness, int speed)
        {
            if (effect < 0 || effect >= Effects) throw new ArgumentOutOfRangeException(nameof(effect));
            if (brightness < 0 || brightness > 5) throw new ArgumentOutOfRangeException(nameof(brightness));
            if (speed < 0 || speed > 2) throw new ArgumentOutOfRangeException(nameof(speed));
            return new byte[] { 0x07, 0xFF, 0xFF, (byte)effect, (byte)brightness, (byte)speed, 0, 0 };
        }
        public static byte[] AskVersion() => new byte[] { 0x07, 0xF1, 0, 0, 0, 0, 0, 0 };
        public static byte[] FactoryLights() => new byte[] { 0x07, 0xF0, 0xAA, 0, 0, 0, 0, 0 };

        /// <summary>Ultima barriera prima dell'USB: passa solo ciò che combacia con i tre messaggi noti.</summary>
        public static bool Allowed(byte[] m)
        {
            if (m == null || m.Length != Length || m[0] != 0x07) return false;
            if (m[1] == 0xFF) return m[2] == 0xFF && m[3] < Effects && m[4] <= 5 && m[5] <= 2 && m[6] == 0 && m[7] == 0;
            for (int i = 3; i < Length; i++) if (m[i] != 0) return false;
            return (m[1] == 0xF1 && m[2] == 0) || (m[1] == 0xF0 && m[2] == 0xAA);
        }

        /// <summary>L'interfaccia della DK61SE usata dal software originale: VID 1A2C, interfaccia 1, raccolta 7.</summary>
        public static bool IsConfigPath(string path)
        {
            path = (path ?? "").ToLowerInvariant();
            return path.Contains("vid_1a2c&") && path.Contains("&mi_01") && path.Contains("&col07");
        }
    }
}
