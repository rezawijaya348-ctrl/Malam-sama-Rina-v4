using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MRezStudio
{
    public enum Lang { Indonesia = 0, English = 1 }

    [Serializable] public class LocEntry { public string key; public string id; public string en; }
    [Serializable] public class LocFile { public LocEntry[] entries; }

    /// <summary>
    /// Sistem lokalisasi terpusat. Semua teks ada di Resources/Localization/strings.json
    /// (kolom: key, id, en). Pilihan bahasa disimpan di PlayerPrefs.
    /// </summary>
    public static class Loc
    {
        const string PrefKey = "mrez_lang";
        static Dictionary<string, LocEntry> table;
        static bool initialized;
        static Lang current;

        public static event Action Changed;

        public static Lang Current { get { Init(); return current; } }

        public static void Init()
        {
            if (initialized) return;
            initialized = true;
            table = new Dictionary<string, LocEntry>();
            var ta = Resources.Load<TextAsset>("Localization/strings");
            if (ta != null)
            {
                var f = JsonUtility.FromJson<LocFile>(ta.text);
                if (f != null && f.entries != null)
                    foreach (var e in f.entries) table[e.key] = e;
            }
            else Debug.LogError("[Loc] Resources/Localization/strings.json tidak ditemukan");
            current = (Lang)PlayerPrefs.GetInt(PrefKey, (int)Lang.Indonesia);
        }

        public static void Set(Lang l)
        {
            Init();
            current = l;
            PlayerPrefs.SetInt(PrefKey, (int)l);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        public static void Toggle() { Set(Current == Lang.Indonesia ? Lang.English : Lang.Indonesia); }

        public static string T(string key)
        {
            Init();
            LocEntry e;
            if (!table.TryGetValue(key, out e)) return "[" + key + "]";
            return current == Lang.Indonesia ? e.id : e.en;
        }

        public static string T(string key, params object[] args)
        {
            try { return string.Format(T(key), args); }
            catch (FormatException) { return T(key); }
        }
    }

    /// <summary>Komponen untuk Text UI yang otomatis mengikuti bahasa.</summary>
    [RequireComponent(typeof(Text))]
    public class LocalizedText : MonoBehaviour
    {
        public string key;
        public bool upper;
        Text label;

        void OnEnable()
        {
            label = GetComponent<Text>();
            Loc.Changed += Refresh;
            Refresh();
        }

        void OnDisable() { Loc.Changed -= Refresh; }

        public void SetKey(string k) { key = k; Refresh(); }

        public void Refresh()
        {
            if (label == null) label = GetComponent<Text>();
            if (label == null || string.IsNullOrEmpty(key)) return;
            var s = Loc.T(key);
            label.text = upper ? s.ToUpperInvariant() : s;
        }
    }
}
