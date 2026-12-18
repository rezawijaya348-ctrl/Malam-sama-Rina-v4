using System;
using System.Collections.Generic;

namespace MRezStudio
{
    /// <summary>
    /// Inventory kunci yang benar-benar terhubung ke gameplay.
    /// Setiap warna kunci hanya ada satu dan punya status Hidden/Held/Dropped/Used.
    /// </summary>
    public class Inventory
    {
        readonly KeyStatus[] status = new KeyStatus[KeyColorUtil.Count];
        public event Action Changed;

        public KeyStatus GetStatus(KeyColor c) { return status[(int)c]; }
        public bool Has(KeyColor c) { return status[(int)c] == KeyStatus.Held; }

        public int HeldCount
        {
            get { int n = 0; for (int i = 0; i < status.Length; i++) if (status[i] == KeyStatus.Held) n++; return n; }
        }

        public int UsedCount
        {
            get { int n = 0; for (int i = 0; i < status.Length; i++) if (status[i] == KeyStatus.Used) n++; return n; }
        }

        /// <summary>Kunci masuk inventory. Gagal jika sudah dibawa atau sudah dipakai.</summary>
        public bool AddKey(KeyColor c)
        {
            var s = status[(int)c];
            if (s == KeyStatus.Held || s == KeyStatus.Used) return false;
            status[(int)c] = KeyStatus.Held;
            Fire();
            return true;
        }

        /// <summary>Kunci dipakai membuka gembok: dihapus dari inventory dan tidak bisa dipakai lagi.</summary>
        public bool UseKey(KeyColor c)
        {
            if (!Has(c)) return false;
            status[(int)c] = KeyStatus.Used;
            Fire();
            return true;
        }

        /// <summary>Semua kunci yang dibawa dikeluarkan dari inventory (status Dropped). Mengembalikan daftar warnanya.</summary>
        public List<KeyColor> TakeAllForDrop()
        {
            var list = new List<KeyColor>();
            for (int i = 0; i < status.Length; i++)
            {
                if (status[i] == KeyStatus.Held)
                {
                    status[i] = KeyStatus.Dropped;
                    list.Add((KeyColor)i);
                }
            }
            if (list.Count > 0) Fire();
            return list;
        }

        public void Reset()
        {
            for (int i = 0; i < status.Length; i++) status[i] = KeyStatus.Hidden;
            Fire();
        }

        void Fire() { if (Changed != null) Changed(); }
    }
}
