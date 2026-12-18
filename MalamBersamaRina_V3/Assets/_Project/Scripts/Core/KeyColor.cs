using UnityEngine;

namespace MRezStudio
{
    /// <summary>Empat warna kunci / gembok. Urutan enum dipakai sebagai index array.</summary>
    public enum KeyColor { Blue = 0, Red = 1, Purple = 2, Yellow = 3 }

    /// <summary>Status satu kunci sepanjang permainan.</summary>
    public enum KeyStatus { Hidden = 0, Held = 1, Dropped = 2, Used = 3 }

    public static class KeyColorUtil
    {
        public const int Count = 4;

        public static Color ToColor(this KeyColor c)
        {
            switch (c)
            {
                case KeyColor.Blue: return new Color(0.30f, 0.62f, 1.00f);
                case KeyColor.Red: return new Color(0.95f, 0.12f, 0.12f);
                case KeyColor.Purple: return new Color(0.72f, 0.25f, 0.98f);
                default: return new Color(1.00f, 0.84f, 0.20f);
            }
        }

        public static string LocKey(this KeyColor c) { return "color_" + c.ToString().ToLowerInvariant(); }
        public static string DisplayName(this KeyColor c) { return Loc.T(c.LocKey()); }

        /// <summary>
        /// Menentukan warna gembok dari nama material pada house.glb
        /// (PadlockBody1=biru, PadlockBody=kuning, PadlockBody2=merah, PadlockBody3=ungu).
        /// Jika nama tidak dikenal, dipakai hue warna material.
        /// </summary>
        public static bool TryClassify(string materialName, Color baseColor, out KeyColor result)
        {
            switch (materialName)
            {
                case "PadlockBody1": result = KeyColor.Blue; return true;
                case "PadlockBody": result = KeyColor.Yellow; return true;
                case "PadlockBody2": result = KeyColor.Red; return true;
                case "PadlockBody3": result = KeyColor.Purple; return true;
            }
            float h, s, v;
            Color.RGBToHSV(baseColor, out h, out s, out v);
            if (s < 0.25f) { result = KeyColor.Blue; return false; }
            if (h < 0.05f || h > 0.95f) { result = KeyColor.Red; return true; }
            if (h >= 0.08f && h <= 0.20f) { result = KeyColor.Yellow; return true; }
            if (h >= 0.48f && h <= 0.66f) { result = KeyColor.Blue; return true; }
            if (h >= 0.70f && h <= 0.86f) { result = KeyColor.Purple; return true; }
            result = KeyColor.Blue; return false;
        }
    }
}
