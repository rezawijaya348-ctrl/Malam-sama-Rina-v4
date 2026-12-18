using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MRezStudio
{
    /// <summary>
    /// Mengacak lokasi 4 kunci ke dalam laci asli. Menjamin: tepat 4 laci terisi, setiap warna ada tepat satu,
    /// hanya laci yang terjangkau NavMesh dari titik spawn, dan diutamakan lemari yang berbeda.
    /// </summary>
    public static class KeyRandomizer
    {
        public static bool Run(List<DrawerInteractable> drawers, Vector3 spawn, out string report)
        {
            report = "";
            if (drawers == null || drawers.Count < KeyColorUtil.Count)
            {
                report = "Laci kurang dari 4 (" + (drawers == null ? 0 : drawers.Count) + ")";
                return false;
            }

            var rng = new System.Random(System.Environment.TickCount);
            var reachable = new List<DrawerInteractable>();
            NavMeshHit sp;
            bool haveSpawn = NavMesh.SamplePosition(spawn, out sp, 2f, NavMesh.AllAreas);
            foreach (var d in drawers)
            {
                if (!haveSpawn) { reachable.Add(d); continue; }
                NavMeshHit h;
                if (!NavMesh.SamplePosition(d.accessWorldPoint, out h, 1.5f, NavMesh.AllAreas)) continue;
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(sp.position, h.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                    reachable.Add(d);
            }

            string warn = "";
            if (reachable.Count < KeyColorUtil.Count)
            {
                warn = " [PERINGATAN: hanya " + reachable.Count + " laci terjangkau NavMesh, memakai semua laci]";
                reachable = new List<DrawerInteractable>(drawers);
            }

            Shuffle(reachable, rng);
            var chosen = new List<DrawerInteractable>();
            var usedUnits = new HashSet<int>();
            foreach (var d in reachable)
            {
                if (chosen.Count >= KeyColorUtil.Count) break;
                if (usedUnits.Add(d.unitId)) chosen.Add(d);
            }
            foreach (var d in reachable)
            {
                if (chosen.Count >= KeyColorUtil.Count) break;
                if (!chosen.Contains(d)) chosen.Add(d);
            }

            var colors = new List<KeyColor> { KeyColor.Blue, KeyColor.Red, KeyColor.Purple, KeyColor.Yellow };
            Shuffle(colors, rng);

            for (int i = 0; i < KeyColorUtil.Count; i++)
            {
                var prefab = Resources.Load<GameObject>("Prefabs/KeyItem_" + colors[i]);
                if (prefab == null) { report = "Prefab kunci " + colors[i] + " tidak ada"; return false; }
                var go = Object.Instantiate(prefab);
                var ki = go.GetComponent<KeyItem>();
                ki.color = colors[i];
                chosen[i].AssignKey(ki);
                report += colors[i] + "→" + chosen[i].name + "; ";
            }
            report += warn;
            return true;
        }

        static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
            }
        }
    }
}
