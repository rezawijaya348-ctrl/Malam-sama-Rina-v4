using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MRezStudio
{
    /// <summary>Model kunci di dunia: di dalam laci, atau jatuh di lokasi kematian pemain.</summary>
    public class KeyItem : MonoBehaviour, IInteractable
    {
        public KeyColor color;
        public bool dropped;
        [HideInInspector] public DrawerInteractable ownerDrawer;
        bool taken;
        float t0;

        void Start()
        {
            t0 = Random.value * 6f;
            if (dropped)
            {
                // cahaya kecil agar kunci yang jatuh mudah ditemukan
                var l = new GameObject("DropGlow").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.localPosition = Vector3.up * 0.25f;
                l.type = LightType.Point; l.range = 1.8f; l.intensity = 1.1f; l.color = color.ToColor();
                l.shadows = LightShadows.None;
            }
        }

        void Update()
        {
            if (dropped && !taken)
                transform.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
        }

        public string GetPrompt(PlayerController p)
        {
            return taken ? null : Loc.T("prompt_take_key", color.DisplayName());
        }

        public void Interact(PlayerController p)
        {
            if (taken) return;
            var gm = GameManager.I;
            if (gm == null) return;
            if (!gm.Inventory.AddKey(color)) return;       // masuk INVENTORY
            taken = true;
            if (ownerDrawer != null) ownerDrawer.OnKeyTaken(this);   // menghilang dari laci
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            AudioManager.I.PlayUI("pickup");
            if (HUDController.I != null) HUDController.I.Toast(Loc.T("toast_key_found", color.DisplayName()));
            p.PlayPickupAnimation();
            StartCoroutine(FlyToCamera(p.cam.transform));
        }

        IEnumerator FlyToCamera(Transform cam)
        {
            Vector3 start = transform.position; Vector3 s0 = transform.localScale;
            float t = 0f;
            while (t < 1f && cam != null)
            {
                t += Time.deltaTime / 0.28f;
                Vector3 target = cam.position + cam.forward * 0.25f + Vector3.down * 0.12f;
                transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, t));
                transform.localScale = Vector3.Lerp(s0, s0 * 0.3f, t);
                yield return null;
            }
            Destroy(gameObject);
        }

        /// <summary>
        /// Menjatuhkan semua kunci di lokasi kematian. Kunci adalah objek dunia biasa,
        /// tidak pernah dihapus otomatis, dan tetap ada jika pemain mati lagi.
        /// </summary>
        public static void DropKeys(List<KeyColor> colors, Vector3 center)
        {
            for (int i = 0; i < colors.Count; i++)
            {
                var prefab = Resources.Load<GameObject>("Prefabs/KeyItem_" + colors[i]);
                if (prefab == null) { Debug.LogError("[KeyItem] prefab tidak ada untuk " + colors[i]); continue; }

                float ang = (i * (360f / Mathf.Max(1, colors.Count)) + 20f) * Mathf.Deg2Rad;
                Vector3 off = colors.Count == 1 ? Vector3.zero : new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.4f;
                Vector3 p = center + off;

                RaycastHit hit;
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out hit, 3f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
                else p = center;

                NavMeshHit nh;
                if (NavMesh.SamplePosition(p, out nh, 0.6f, NavMesh.AllAreas)) p = new Vector3(nh.position.x, p.y, nh.position.z);

                var go = Instantiate(prefab, p + Vector3.up * 0.07f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                var ki = go.GetComponent<KeyItem>();
                ki.color = colors[i];
                ki.dropped = true;
                go.SetActive(true);
            }
        }
    }
}
