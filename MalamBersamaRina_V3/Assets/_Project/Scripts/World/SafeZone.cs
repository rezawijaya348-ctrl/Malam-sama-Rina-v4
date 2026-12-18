using UnityEngine;

namespace MRezStudio
{
    /// <summary>
    /// Area aman di dalam pintu utama. Rina tidak boleh masuk (NavMesh Not Walkable + pengecekan ini)
    /// dan tidak bisa menangkap pemain di dalamnya.
    /// </summary>
    public class SafeZone : MonoBehaviour
    {
        public static SafeZone I;
        public Bounds bounds;        // world-space, diisi ProjectBuilder

        void Awake() { I = this; }

        public bool Contains(Vector3 p, float pad = 0f)
        {
            var b = bounds; b.Expand(new Vector3(pad * 2f, 0f, pad * 2f));
            p.y = b.center.y;
            return b.Contains(p);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.player == null) return;
            bool inside = Contains(gm.player.transform.position);
            if (inside != gm.player.InSafeZone)
            {
                gm.player.InSafeZone = inside;
                if (inside && HUDController.I != null) HUDController.I.Toast(Loc.T("toast_safe_zone"));
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.25f);
            Gizmos.DrawCube(bounds.center, bounds.size);
        }
    }
}
