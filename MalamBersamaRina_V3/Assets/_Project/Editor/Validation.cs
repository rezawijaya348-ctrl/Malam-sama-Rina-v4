using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace MRezStudio.EditorTools
{
    /// <summary>
    /// Pengujian otomatis tingkat Editor (struktur scene, NavMesh, aset, logika inventory, lokalisasi).
    /// Bukan pengganti uji bermain di perangkat. Hasil ditulis ke Builds/ValidationReport.txt.
    /// </summary>
    public static class Validation
    {
        static readonly string[] AudioFiles = { "backsound music game", "backsound_chase", "rina mengejar", "Rina menjerit", "sfx_jumpscare", "sfx_heartbeat", "sfx_door", "sfx_pickup", "sfx_footstep", "walking sound efek", "Lari", "sfx_beep" };

        [MenuItem("MR.REZ STUDIO/Run Validation")]
        public static void RunMenu() { var f = Run(); Debug.Log(f.Count == 0 ? "VALIDASI OK" : "VALIDASI GAGAL: " + f.Count); }

        public static List<string> Run()
        {
            var fail = new List<string>(); var log = new StringBuilder();
            Check(fail, log, "Scene Game ada", File.Exists(ProjectBuilder.ScenesDir + "Game.unity"));
            EditorSceneManager.OpenScene(ProjectBuilder.ScenesDir + "Game.unity", OpenSceneMode.Single);

            var drawers = Object.FindObjectsOfType<DrawerInteractable>();
            Check(fail, log, "27 laci asli (ditemukan " + drawers.Length + ")", drawers.Length == 27);
            var pads = Object.FindObjectsOfType<PadlockInteractable>();
            Check(fail, log, "4 gembok dengan 4 warna berbeda", pads.Length == 4 && pads.Select(p => p.color).Distinct().Count() == 4);
            var door = Object.FindObjectOfType<MainDoor>();
            Check(fail, log, "Pintu utama terhubung ke 4 gembok", door != null && door.padlocks != null && door.padlocks.Length == 4);
            var sz = Object.FindObjectOfType<SafeZone>();
            var gm = Object.FindObjectOfType<GameManager>();
            Check(fail, log, "GameManager, player, Rina, spawn", gm != null && gm.player != null && gm.rina != null && gm.spawnPoint != null);
            Check(fail, log, "HUD ada", Object.FindObjectOfType<HUDController>() != null);

            if (gm != null && sz != null)
            {
                Check(fail, log, "Spawn berada di dalam Safe Zone", sz.Contains(gm.spawnPoint.position));
                NavMeshHit h;
                Check(fail, log, "Spawn berada di NavMesh", NavMesh.SamplePosition(gm.spawnPoint.position, out h, 1.5f, NavMesh.AllAreas));
                var c = sz.bounds.center;
                Check(fail, log, "Pusat Safe Zone BUKAN area yang bisa dilalui Rina", !NavMesh.SamplePosition(new Vector3(c.x, gm.spawnPoint.position.y, c.z), out h, 0.3f, NavMesh.AllAreas));
                Check(fail, log, "Rina berada di NavMesh", NavMesh.SamplePosition(gm.rina.transform.position, out h, 1.5f, NavMesh.AllAreas));

                NavMeshHit sp; NavMesh.SamplePosition(gm.spawnPoint.position, out sp, 1.5f, NavMesh.AllAreas);
                int reach = 0;
                foreach (var d in drawers)
                {
                    NavMeshHit dh; var path = new NavMeshPath();
                    if (NavMesh.SamplePosition(d.accessWorldPoint, out dh, 1.5f, NavMesh.AllAreas) && NavMesh.CalculatePath(sp.position, dh.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) reach++;
                }
                log.AppendLine("Laci terjangkau dari spawn: " + reach + "/" + drawers.Length);
                Check(fail, log, "Minimal 8 laci terjangkau dari spawn (agar 4 kunci bisa diacak)", reach >= 8);
                foreach (var p in pads)
                {
                    NavMeshHit ph;
                    bool near = NavMesh.SamplePosition(p.transform.position, out ph, 2.5f, NavMesh.AllAreas);
                    Check(fail, log, "Gembok " + p.color + " dapat didekati dari NavMesh", near);
                }
            }

            foreach (KeyColor kc in System.Enum.GetValues(typeof(KeyColor)))
                Check(fail, log, "Prefab kunci " + kc, Resources.Load<GameObject>("Prefabs/KeyItem_" + kc) != null);
            Check(fail, log, "Animator Controller Rina", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ProjectBuilder.ControllerPath) != null);
            foreach (var a in AudioFiles) Check(fail, log, "Audio asli: " + a, Resources.Load<AudioClip>("Audio/" + a) != null);

            // lokalisasi
            Loc.Init();
            var ta = Resources.Load<TextAsset>("Localization/strings");
            var lf = JsonUtility.FromJson<LocFile>(ta.text);
            Check(fail, log, "Semua key lokalisasi punya teks ID dan EN", lf.entries.All(e => !string.IsNullOrEmpty(e.id) && !string.IsNullOrEmpty(e.en)));
            var old = Loc.Current;
            Loc.Set(Lang.English); string en = Loc.T("unlock_padlock"); Loc.Set(Lang.Indonesia); string id = Loc.T("unlock_padlock"); Loc.Set(old);
            Check(fail, log, "Bahasa berpindah (UNLOCK PADLOCK / BUKA GEMBOK)", en == "UNLOCK PADLOCK" && id == "BUKA GEMBOK");

            // logika inventory
            var inv = new Inventory();
            Check(fail, log, "Inventory: tambah kunci", inv.AddKey(KeyColor.Red) && inv.Has(KeyColor.Red));
            Check(fail, log, "Inventory: kunci tidak bisa ganda", !inv.AddKey(KeyColor.Red));
            inv.AddKey(KeyColor.Blue); inv.AddKey(KeyColor.Purple);
            var dropped = inv.TakeAllForDrop();
            Check(fail, log, "Inventory: semua kunci jatuh & inventory kosong", dropped.Count == 3 && inv.HeldCount == 0 && inv.GetStatus(KeyColor.Red) == KeyStatus.Dropped);
            Check(fail, log, "Inventory: kunci jatuh bisa diambil lagi", inv.AddKey(KeyColor.Red));
            Check(fail, log, "Inventory: kunci dipakai lalu hilang", inv.UseKey(KeyColor.Red) && !inv.Has(KeyColor.Red) && !inv.UseKey(KeyColor.Red) && !inv.AddKey(KeyColor.Red));

            Directory.CreateDirectory("Builds");
            File.WriteAllText("Builds/ValidationReport.txt", log.ToString());
            Debug.Log("[Validation]\n" + log);
            return fail;
        }

        static void Check(List<string> fail, StringBuilder log, string name, bool ok)
        {
            log.AppendLine((ok ? "[OK]   " : "[GAGAL] ") + name);
            if (!ok) fail.Add(name);
        }
    }
}
